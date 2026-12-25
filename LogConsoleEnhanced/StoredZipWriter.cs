using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>
/// Streaming ZIP (STORE, method 0) writer implemented using only the core runtime.
/// The caller owns the seekable output and must explicitly Complete before publishing.
/// Local headers are patched on entry close, so no entry contents are buffered in memory.
/// </summary>
internal sealed class StoredZipWriter : IDisposable {
  const ushort Utf8Flag = 0x0800;
  const ushort Zip64Version = 45;
  const ushort ClassicVersion = 20;
  const uint U32Limit = uint.MaxValue;
  static readonly uint[] CrcTable = BuildCrcTable();
  static readonly Encoding Utf8 = new UTF8Encoding(false, true);
  readonly Stream output;
  readonly BinaryWriter writer;
  readonly CancellationToken token;
  readonly List<Entry> entries = new List<Entry>();
  readonly HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
  EntryStream active;
  bool completed, disposed, faulted;

  sealed class Entry {
    internal byte[] Name;
    internal long Offset, Size;
    internal uint Crc;
    internal bool Directory;
    internal ushort Time, Date;
    internal bool LargeSize { get { return Size >= U32Limit; } }
    internal bool LargeOffset { get { return Offset >= U32Limit; } }
    internal ushort Version { get { return LargeSize || LargeOffset ? Zip64Version : ClassicVersion; } }
  }

  internal StoredZipWriter(Stream output, CancellationToken token = default(CancellationToken)) {
    if (output == null || !output.CanWrite || !output.CanSeek || output.Position != 0 || output.Length != 0)
      throw new ArgumentException("ZIP requires a new writable, seekable stream.", "output");
    this.output = output;
    this.token = token;
    writer = new BinaryWriter(output, Utf8, true);
  }

  static uint[] BuildCrcTable() {
    var table = new uint[256];
    for (int i = 0; i < table.Length; ++i) {
      uint c = (uint)i;
      for (int bit = 0; bit < 8; ++bit)
        c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
      table[i] = c;
    }
    return table;
  }

  void CheckReady() {
    if (disposed) throw new ObjectDisposedException("StoredZipWriter");
    if (completed || faulted) throw new InvalidOperationException("ZIP is completed or faulted.");
    if (active != null) throw new InvalidOperationException("Close the current ZIP entry first.");
    token.ThrowIfCancellationRequested();
  }

  internal Stream OpenEntry(string name) {
    return OpenEntry(name, false);
  }

  internal void AddDirectory(string name) {
    using (OpenEntry(name, true)) { }
  }

  Stream OpenEntry(string name, bool directory) {
    CheckReady();
    if (string.IsNullOrEmpty(name) || name.IndexOf('\\') >= 0 || name.IndexOf(':') >= 0
        || name.IndexOf('\0') >= 0)
      throw new ArgumentException("ZIP entry must be a relative file path.", "name");
    foreach (string part in name.Split('/'))
      if (part.Length == 0 || part == "." || part == "..")
        throw new ArgumentException("Invalid ZIP entry path.", "name");
    if (directory) name += "/";
    byte[] data = Utf8.GetBytes(name);
    if (data.Length > ushort.MaxValue) throw new ArgumentException("ZIP entry name too long.", "name");
    if (!names.Add(name)) throw new ArgumentException("Duplicate ZIP entry.", "name");

    var now = DateTime.Now;
    int year = Math.Max(1980, Math.Min(2107, now.Year));
    var entry = new Entry {
      Name = data, Offset = output.Position, Directory = directory,
      Time = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2)),
      Date = (ushort)(((year - 1980) << 9) | (now.Month << 5) | now.Day)
    };
    try {
      writer.Write(0x04034b50u);
      writer.Write(entry.Version);
      writer.Write(Utf8Flag);
      writer.Write((ushort)0); // STORE
      writer.Write(entry.Time);
      writer.Write(entry.Date);
      writer.Write(0u); // CRC, compressed and uncompressed size patched at close
      writer.Write(0u);
      writer.Write(0u);
      writer.Write((ushort)data.Length);
      writer.Write((ushort)20);
      writer.Write(data);
      // Reserve space for ZIP64 sizes without guessing the eventual length.
      // For normal files this is an ignorable private extra field.
      writer.Write((ushort)0x4c43);
      writer.Write((ushort)16);
      writer.Write(0UL);
      writer.Write(0UL);
      active = new EntryStream(this, entry);
      return active;
    } catch { faulted = true; throw; }
  }

  void EndEntry(EntryStream stream, Entry entry, uint crc, long size) {
    if (active != stream) return;
    active = null;
    if (faulted || disposed) return;
    try {
      entry.Crc = crc;
      entry.Size = size;
      long end = output.Position;
      output.Position = entry.Offset + 4;
      writer.Write(entry.Version);
      output.Position = entry.Offset + 14;
      writer.Write(crc);
      uint size32 = entry.LargeSize ? U32Limit : (uint)size;
      writer.Write(size32);
      writer.Write(size32);
      if (entry.LargeSize) {
        output.Position = entry.Offset + 30 + entry.Name.Length;
        writer.Write((ushort)1); // ZIP64 extended information
        writer.Write((ushort)16);
        writer.Write((ulong)size);
        writer.Write((ulong)size);
      }
      output.Position = end;
      entries.Add(entry);
    } catch { faulted = true; throw; }
  }

  internal void Complete() {
    CheckReady();
    try {
      long centralStart = output.Position;
      foreach (var entry in entries) {
        token.ThrowIfCancellationRequested();
        int extraData = (entry.LargeSize ? 16 : 0) + (entry.LargeOffset ? 8 : 0);
        writer.Write(0x02014b50u);
        writer.Write(entry.Version); // made by (DOS, version)
        writer.Write(entry.Version);
        writer.Write(Utf8Flag);
        writer.Write((ushort)0);
        writer.Write(entry.Time);
        writer.Write(entry.Date);
        writer.Write(entry.Crc);
        uint size32 = entry.LargeSize ? U32Limit : (uint)entry.Size;
        writer.Write(size32);
        writer.Write(size32);
        writer.Write((ushort)entry.Name.Length);
        writer.Write((ushort)(extraData == 0 ? 0 : extraData + 4));
        writer.Write((ushort)0); // comment length
        writer.Write((ushort)0); // start disk
        writer.Write((ushort)0); // internal attrs
        writer.Write(entry.Directory ? 0x10u : 0u); // DOS directory attribute
        writer.Write(entry.LargeOffset ? U32Limit : (uint)entry.Offset);
        writer.Write(entry.Name);
        if (extraData != 0) {
          writer.Write((ushort)1);
          writer.Write((ushort)extraData);
          if (entry.LargeSize) {
            writer.Write((ulong)entry.Size);
            writer.Write((ulong)entry.Size);
          }
          if (entry.LargeOffset) writer.Write((ulong)entry.Offset);
        }
      }
      long centralSize = output.Position - centralStart;
      bool largeCount = entries.Count >= ushort.MaxValue;
      bool largeCentral = centralSize >= U32Limit || centralStart >= U32Limit;
      if (largeCount || largeCentral) {
        long zip64End = output.Position;
        writer.Write(0x06064b50u);
        writer.Write(44UL); // bytes following this size field
        writer.Write(Zip64Version);
        writer.Write(Zip64Version);
        writer.Write(0u); writer.Write(0u); // single disk
        writer.Write((ulong)entries.Count);
        writer.Write((ulong)entries.Count);
        writer.Write((ulong)centralSize);
        writer.Write((ulong)centralStart);
        writer.Write(0x07064b50u);
        writer.Write(0u);
        writer.Write((ulong)zip64End);
        writer.Write(1u);
      }
      writer.Write(0x06054b50u);
      writer.Write((ushort)0); writer.Write((ushort)0);
      ushort count = largeCount ? ushort.MaxValue : (ushort)entries.Count;
      writer.Write(count); writer.Write(count);
      writer.Write(centralSize >= U32Limit ? U32Limit : (uint)centralSize);
      writer.Write(centralStart >= U32Limit ? U32Limit : (uint)centralStart);
      writer.Write((ushort)0);
      token.ThrowIfCancellationRequested();
      writer.Flush();
      completed = true;
    } catch { faulted = true; throw; }
  }

  public void Dispose() {
    // Never complete an incomplete or cancelled archive implicitly.
    if (disposed) return;
    disposed = true;
    writer.Dispose();
  }

  sealed class EntryStream : Stream {
    readonly StoredZipWriter owner;
    readonly Entry entry;
    uint crc = uint.MaxValue;
    long size;
    bool closed;
    internal EntryStream(StoredZipWriter owner, Entry entry) {
      this.owner = owner; this.entry = entry;
    }
    void CheckOpen() {
      if (closed || owner.disposed) throw new ObjectDisposedException("ZIP entry");
      owner.token.ThrowIfCancellationRequested();
      if (owner.faulted) throw new IOException("ZIP writer is faulted.");
    }
    public override void Write(byte[] buffer, int offset, int count) {
      CheckOpen();
      if (buffer == null) throw new ArgumentNullException("buffer");
      if (offset < 0 || count < 0 || offset > buffer.Length - count)
        throw new ArgumentOutOfRangeException();
      try {
        while (count > 0) {
          owner.token.ThrowIfCancellationRequested();
          int chunk = Math.Min(count, 65536);
          owner.output.Write(buffer, offset, chunk);
          for (int i = offset; i < offset + chunk; ++i)
            crc = CrcTable[(crc ^ buffer[i]) & 0xff] ^ (crc >> 8);
          size = checked(size + chunk);
          offset += chunk;
          count -= chunk;
        }
      } catch { owner.faulted = true; throw; }
    }
    protected override void Dispose(bool disposing) {
      if (!closed) {
        closed = true;
        if (disposing) owner.EndEntry(this, entry, crc ^ uint.MaxValue, size);
      }
      base.Dispose(disposing);
    }
    public override bool CanRead { get { return false; } }
    public override bool CanSeek { get { return false; } }
    public override bool CanWrite { get { return !closed && !owner.disposed; } }
    public override long Length { get { throw new NotSupportedException(); } }
    public override long Position {
      get { throw new NotSupportedException(); }
      set { throw new NotSupportedException(); }
    }
    public override void Flush() { CheckOpen(); owner.output.Flush(); }
    public override int Read(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
    public override void SetLength(long value) { throw new NotSupportedException(); }
  }
}
}

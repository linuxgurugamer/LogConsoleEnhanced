// Minimal substitutes for the KSP/Unity services used by the linked production classes.
// The actual filter, interceptor, log record and in-memory aggregators are compiled from Source.
using System;

namespace KSPDev.ConfigUtils {
  [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
  public sealed class PersistentFieldsFileAttribute : Attribute {
    public PersistentFieldsFileAttribute(string path, string node) {}
  }

  [AttributeUsage(AttributeTargets.Field)]
  public sealed class PersistentFieldAttribute : Attribute {
    public PersistentFieldAttribute(string key) {}
    public bool isCollection { get; set; }
  }
}

namespace UnityEngine {
  public enum LogType { Error, Assert, Warning, Log, Exception }

  public static class Application {
    public static event Action<string, string, LogType> logMessageReceived;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Emit(string message, string trace, LogType type) {
      if (logMessageReceived != null) {
        logMessageReceived(message, trace, type);
      }
    }
  }

  public static class Debug {
    public static void LogWarning(string message) {}
    public static void LogWarningFormat(string format, params object[] args) {}
    public static void LogErrorFormat(string format, params object[] args) {}
  }
}

public static class KSPUtil {
  public static string ApplicationRootPath = System.IO.Path.GetTempPath();
}


// Simulates the ModuleManager logging wrapper reported in the user's captured logs.
namespace ModuleManager.UnityLogHandle {
  public static class InterceptLogHandler {
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void LogFormat(string message, UnityEngine.LogType type) {
      UnityEngine.Application.Emit(message, "", type);
    }
  }
}

///
/// Define Log as a internal or public static in a single class
/// Make sure it is initialized before first use
/// Use the "using static" directive to remove the need to reference the entire class path:
/// 
/// 
/// using static MyNameSpace.MyClass;
/// 
/// [KSPAddon(KSPAddon.Startup.Instantly, true)]
/// public class InitLog : MonoBehaviour
/// {
///     protected void Awake()
///     {
///         Log = new KSP_Log.Log("DangIt"
/// #if DEBUG
///                 , KSP_Log.Log.LEVEL.INFO
/// #endif
///                 );
///     }
/// }
/// 
/// ===========================
/// 
/// using KSP_Log;
/// namespace MyNameSpace
/// {
///     public class MyClass
///     {
///         public static KSP_Log.Log Log;
///     }
/// }
/// ===========================
/// 
/// using static MyNameSpace.MyClass;
/// Class SecondClass
/// {
///     void Start()
///     {
///         Log.Info("Start");
///         
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using SpaceTuxUtility;

#region NO_LOCALIZATION

namespace KSP_Log
{
    /// <summary>
    /// Logging class
    /// </summary>
    public class Log
    {
        static bool FirstDelete = false;
        internal string logPath = "";

        FileStream stream;
        StreamWriter writer;

        static Dictionary<string, StreamWriter> allWriters = new Dictionary<string, StreamWriter>();
        /// <summary>
        /// Log level
        /// </summary>
        public enum LEVEL
        {
            OFF = 0,
            ERROR = 1,
            WARNING = 2,
            INFO = 3,
            DETAIL = 4,
            TRACE = 5
        };
        string PREFIX = "";

        internal static string normalizedRootPath = "";
        internal static string logsDirPath = "";

        /// <summary>
        /// Used to initialize the class. 
        /// </summary>
        /// <param name="title">Title to be displayed in the log file as the prefix to a line</param>
        public Log(string title)
        {
            VerifyLogPath();
            setTitle(title);
        }

        /// <summary>
        /// Initialize the class and set the level
        /// </summary>
        /// <param name="title"></param>
        /// <param name="level"></param>
        public Log(string title, LEVEL level)
        {
            VerifyLogPath();

            setTitle(title);
            SetLevel(level);
        }

        void VerifyLogPath()
        {
            // Makes sure the directory for the logs exists
            // The delete all existing logs and subdirs the first time this is called
            // OK to ignore errors if they don't exist
            //

            if (string.IsNullOrEmpty(normalizedRootPath))
            {
                //normalizedRootPath = AppDomain.CurrentDomain.BaseDirectory;
                normalizedRootPath = SpaceTuxUtility.AppRootPath.Path;
                if (!string.IsNullOrEmpty(normalizedRootPath))
                {
                    logsDirPath = Path.Combine(normalizedRootPath, "Logs", "SpaceTux");
                }
                else
                {
                    UnityEngine.Debug.Log("Startup.normalizedrootPath is null");
                    return;
                }
            }
            if (string.IsNullOrEmpty(logsDirPath))
                return;
            Directory.CreateDirectory(logsDirPath);
            if (!FirstDelete)
            {
                FirstDelete = true;
                foreach (string file in Directory.GetFiles(logsDirPath))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch { }
                }
                foreach (string dir in Directory.GetDirectories(logsDirPath))
                {
                    try
                    {
                        Directory.Delete(dir, true);
                    }
                    catch { }
                }
            }

        }
        void WriteStream(LEVEL level, string str)
        {
            // The constructors always call setTitle; if the writer is still null the log file could not be created.
            // Calling setTitle(null) here, as before, would silently rename this log to "Default".
            if (writer != null)
            {
                string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                writer.Write(level.ToString() + ":" + timestamp + "  " + str + "\n");
                writer.Flush();
            }
        }

        /// <summary>
        /// Sets the title
        /// </summary>
        /// <param name="title">Title to be displayed in the log file as the prefix to a line</param>
        public void setTitle(string title)
        {
            if (title == "" || title == null)
                title = "Default";
            PREFIX = title + ": ";
            // Do not close the current writer: it is shared (allWriters) with every other Log that uses the same title
            writer = null;
            VerifyLogPath();
            if (string.IsNullOrEmpty(logsDirPath))
                return;

            // The title is used as file name, so replace characters that are not allowed in one
            string fileName = title;
            foreach (char c in Path.GetInvalidFileNameChars())
                fileName = fileName.Replace(c, '_');

            #region NO_LOCALIZATION
            logPath = Path.Combine(logsDirPath, fileName + ".log");
            #endregion

            if (allWriters.ContainsKey(logPath))
            {
                writer = allWriters[logPath];
            }
            else
            {
                try
                {
                    stream = new FileStream(logPath, FileMode.Create);
                    if (stream != null)
                    {
                        writer = new StreamWriter(stream);
                        allWriters.Add(logPath, writer);
                    }
                    else
                    {
                        UnityEngine.Debug.Log("UNKNOWN Error creating filestream [" + logPath + "]");
                        writer = null;
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.Log("FATAL Error creating log file [" + logPath + "]: " + ex.Message);
                    writer = null;
                }
            }
        }

        /// <summary>
        /// Current log level
        /// </summary>
        public LEVEL level = LEVEL.ERROR;


        /// <summary>
        /// Returns the current log level
        /// </summary>
        /// <returns>LEVEL</returns>
        public LEVEL GetLevel()
        {
            return level;
        }

        /// <summary>
        /// Sets the current log level
        /// </summary>
        /// <param name="level"></param>
        public void SetLevel(LEVEL level)
        {
            this.level = level;
        }

        /// <summary>
        /// Returns the current log level
        /// </summary>
        /// <returns>Current loglevel</returns>
        public LEVEL GetLogLevel()
        {
            return level;
        }

        private bool IsLevel(LEVEL level)
        {
            return this.level == level;
        }

        /// <summary>
        /// Returns true if the specified level is greaterthan or equal the the log level
        /// </summary>
        /// <param name="level"></param>
        /// <returns>True if logable</returns>
        public bool IsLogable(LEVEL level)
        {
            return level <= this.level;
        }

        /// <summary>
        /// Logs at a TRACE level
        /// </summary>
        /// <param name="msg"></param>
        public void Trace(String msg)
        {
            if (IsLogable(LEVEL.TRACE))
            {
                UnityEngine.Debug.Log(PREFIX + msg);
                WriteStream(LEVEL.TRACE, msg);
            }
        }

        /// <summary>
        /// Logs at a DETAIL level
        /// </summary>
        /// <param name="msg"></param>
        public void Detail(String msg)
        {
            if (IsLogable(LEVEL.DETAIL))
            {
                UnityEngine.Debug.Log(PREFIX + msg);
                WriteStream(LEVEL.DETAIL, msg);
            }
        }

        /// <summary>
        /// Logs at a DETAIL level
        /// </summary>
        /// <param name="msg"></param>
        public void Debug(string msg) => Detail(msg);

        /// <summary>
        /// Logs at an INFO level.  If not compiled in DEBUG mode, this is compiled away by the compiler and does not log anything
        /// </summary>
        /// <param name="msg"></param>
        //[ConditionalAttribute("DEBUG")]
        public void Info(String msg)
        {
            if (IsLogable(LEVEL.INFO))
            {
                UnityEngine.Debug.Log(PREFIX + msg);
                WriteStream(LEVEL.INFO, msg);
            }
        }

        /// <summary>
        /// Logs at an info level, this variant allows message formatting
        /// </summary>
        /// <param name="messageOrFormat"></param>
        /// <param name="args"></param>
        public void Info(object messageOrFormat, params object[] args)
        {
            Info(GetLogMessage(messageOrFormat, args));
        }

        /// <summary>
        /// Logs at an error level, this variant allows message formatting
        /// </summary>
        /// <param name="messageOrFormat"></param>
        /// <param name="args"></param>
        public void Error(object messageOrFormat, params object[] args)
        {
            Error(GetLogMessage(messageOrFormat, args));
        }

        /// <summary>
        /// Logs at an warn level, this variant allows message formatting
        /// </summary>
        /// <param name="messageOrFormat"></param>
        /// <param name="args"></param>
        public void Warn(object messageOrFormat, params object[] args)
        {
            Warning(GetLogMessage(messageOrFormat, args));
        }


        /// <summary>
        /// Logs at any level.  If not compiled in DEBUG mode, this is compiled away by the compiler and does not log anything
        /// </summary>
        /// <param name="msg"></param>
        //[ConditionalAttribute("DEBUG")]
        public void Test(String msg)
        {
            //if (IsLogable(LEVEL.INFO))

            {
                UnityEngine.Debug.LogWarning(PREFIX + "TEST:" + msg);
                WriteStream(LEVEL.INFO, msg);
            }
        }

        /// <summary>
        /// Logs at a WARNING level
        /// </summary>
        /// <param name="msg"></param>
        public void Warning(String msg)
        {
            if (IsLogable(LEVEL.WARNING))
            {
                UnityEngine.Debug.LogWarning(PREFIX + msg);
                WriteStream(LEVEL.WARNING, msg);
            }
        }

        /// <summary>
        /// Logs at an ERROR level
        /// </summary>
        /// <param name="msg"></param>
        public void Error(String msg)
        {
            if (IsLogable(LEVEL.ERROR))
            {
                UnityEngine.Debug.LogError(PREFIX + msg);
                WriteStream(LEVEL.ERROR, msg);
            }
        }

        /// <summary>
        /// Logs exception
        /// </summary>
        /// <param name="exception"></param>
        public void Exception(Exception exception)
        {
            // ToString includes the type, message, inner exceptions and the stack trace
            Error("exception caught: " + exception);
        }

        public void Error(Exception exception) => Exception(exception);

        /// <summary>
        /// Log exception
        /// </summary>
        /// <param name="name"></param>
        /// <param name="exception"></param>
        public void Exception(string name, Exception exception)
        {
            Error(name + " exception caught: " + exception);
        }

        private string GetLogMessage(object messageOrFormat, object[] args)
        {
            string message = messageOrFormat == null ? "null" : messageOrFormat.ToString();
            if (args != null && args.Length > 0)
            {
                message = String.Format(message, args);
            }
            // The PREFIX is added by Info/Warning/Error, so it is not added here
            return message;
        }

    }
}
#endregion

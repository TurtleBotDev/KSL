using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace KSL
{
    internal sealed class Engine : IDisposable
    {
        // Load only our own absolute path. KSP scans .dll files as managed assemblies.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string filename);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr NewVm(int compiler);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void FreeVm(IntPtr vm);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int RunVm(IntPtr vm, byte[] src, int count, int ms, out IntPtr output, out int size);

        static readonly object Gate = new object();
        static NewVm create;
        static FreeVm release;
        static RunVm run;
        IntPtr handle;

        public static void Load(string directory)
        {
            lock (Gate)
            {
                if (run != null) return;
                var lib = LoadLibraryW(Path.GetFullPath(Path.Combine(directory, "KslEngine.win64")));
                if (lib == IntPtr.Zero)
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Cannot load KslEngine.win64");
                create = (NewVm)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"ksl_new"), typeof(NewVm));
                release = (FreeVm)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"ksl_free"), typeof(FreeVm));
                run = (RunVm)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"ksl_eval"), typeof(RunVm));
            }
        }

        public Engine(bool compiler = false)
        {
            handle = create(compiler ? 1 : 0);
            if (handle == IntPtr.Zero) throw new Exception("Unable to start script engine");
        }
        public void Dispose()
        {
            if (handle != IntPtr.Zero) release(handle);
            handle = IntPtr.Zero;
        }

        public string Eval(string code, int timeout = 100)
        {
            if (handle == IntPtr.Zero) throw new ObjectDisposedException(nameof(Engine));
            var data = Encoding.UTF8.GetBytes(code + "\0");
            int error = run(handle, data, data.Length-1, timeout, out var output, out int size);
            if (error == 2) throw new TimeoutException("Script stalled. Use await wait.tick() inside loops.");
            if (output == IntPtr.Zero) throw new Exception("Could not read script result");
            if (size > 16000000) throw new Exception("Oversized script response");
            byte[] result = new byte[size];
            Marshal.Copy(output, result, 0, size);
            string text = Encoding.UTF8.GetString(result);
            if (error != 0) throw new Exception(text);
            return text;
        }

        public static string Resource(string name)
        {
            using (var read = new StreamReader(typeof(Engine).Assembly.GetManifestResourceStream(name)))
                return read.ReadToEnd();
        }

        public static string Quote(string text)
        {
            var b = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32 || c == '\u2028' || c == '\u2029') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }

    internal sealed class Compilation
    {
        public volatile bool Finished;
        public string Code, Error;

        // TypeScript never executes authored code here. The VM is private to this thread.
        public Compilation(string folder)
        {
            var worker = new Thread(() =>
            {
                try
                {
                    var files = Projects.Snapshot(folder);
                    using (var compiler = new Engine(true))
                    {
                        compiler.Eval(Engine.Resource("typescript.js") + "\n;void 0", 15000);
                        compiler.Eval(Engine.Resource("compile.js"));
                        Code = compiler.Eval("compile(" + files + ")", 15000);
                    }
                }
                catch (Exception e) { Error = e.Message; }
                finally { Finished = true; }
            }, 8 * 1024 * 1024);
            worker.IsBackground = true;
            worker.Start();
        }
    }
}

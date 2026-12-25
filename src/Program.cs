using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

/// <summary>Entry point. The NAudio libraries are embedded so that the EXE runs without any other files.</summary>
internal static class Program
{
    private static readonly Dictionary<string, Assembly> Libraries = new Dictionary<string, Assembly>();

    [STAThread]
    private static void Main()
    {
        UseEmbeddedLibraries();
        // Keeps .NET error messages in the same language as the app.
        Thread.CurrentThread.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Start();
    }

    /// <summary>A separate method, so .NET only looks for the libraries once they are available.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Start()
    {
        Overlay.Run();
    }

    internal static void UseEmbeddedLibraries()
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs args)
        {
            return Load(new AssemblyName(args.Name).Name + ".dll");
        };
    }

    private static Assembly Load(string file)
    {
        lock (Libraries)
        {
            Assembly library;
            if (Libraries.TryGetValue(file, out library)) return library;
            using (Stream stream = typeof(Program).Assembly.GetManifestResourceStream(file))
            {
                if (stream == null) return null;
                var content = new byte[stream.Length];
                int read = 0;
                while (read < content.Length)
                {
                    int count = stream.Read(content, read, content.Length - read);
                    if (count == 0) throw new EndOfStreamException();
                    read += count;
                }
                library = Assembly.Load(content);
            }
            Libraries[file] = library;
            return library;
        }
    }
}

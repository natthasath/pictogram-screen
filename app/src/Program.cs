using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

namespace PictogramScreen
{
    static class Program
    {
        public const string AppName = "Pictogram Screen";

        // %LOCALAPPDATA%\PictogramScreen — runtime files, WebView2 profile.
        public static readonly string LocalDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PictogramScreen");

        // Files embedded in the exe are unpacked here once per build.
        public static string RuntimeDir;

        public static string WebDir { get { return Path.Combine(RuntimeDir, "web"); } }
        public static string BinDir { get { return Path.Combine(RuntimeDir, "bin"); } }

        [STAThread]
        static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, @"Local\PictogramScreen", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Pictogram Screen กำลังทำงานอยู่แล้วในถาดระบบ (system tray)\n\nPictogram Screen is already running in the system tray.",
                        AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                ExtractRuntime();
                AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Run();
            }
        }

        // Kept separate so WebView2 types are only loaded after AssemblyResolve is hooked.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run()
        {
            Application.Run(new TrayApp());
        }

        static void ExtractRuntime()
        {
            var asm = Assembly.GetExecutingAssembly();
            var root = Path.Combine(LocalDir, "runtime");
            RuntimeDir = Path.Combine(root, asm.ManifestModule.ModuleVersionId.ToString("N"));
            var marker = Path.Combine(RuntimeDir, ".complete");
            if (File.Exists(marker)) return;

            // Remove files left by older builds.
            if (Directory.Exists(root))
            {
                foreach (var old in Directory.GetDirectories(root))
                {
                    try { Directory.Delete(old, true); } catch { }
                }
            }

            foreach (var name in asm.GetManifestResourceNames())
            {
                if (!name.StartsWith("web/") && !name.StartsWith("bin/")) continue;
                var path = Path.Combine(RuntimeDir, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var src = asm.GetManifestResourceStream(name))
                using (var dst = File.Create(path))
                {
                    src.CopyTo(dst);
                }
            }
            File.WriteAllText(marker, DateTime.Now.ToString("o"));
        }

        static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            var path = Path.Combine(BinDir, new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }
    }
}

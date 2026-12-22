using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Doorstop
{
    public static class Entrypoint
    {
        public static void Start()
        {
            try
            {
                string dir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? ".";
                File.WriteAllText(Path.Combine(dir, "DandadanMatePlugin.log"), $"[{DateTime.Now:HH:mm:ss}] Doorstop.Entrypoint.Start() OK!\n");
                var t = new Thread(WaitAndAttach) { IsBackground = true };
                t.Start();
            }
            catch { }
        }

        private static void WaitAndAttach()
        {
            string dir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? ".";
            string log = Path.Combine(dir, "DandadanMatePlugin.log");
            try
            {
                // Wait until Assembly-CSharp is loaded and Unity has finished ReloadAssembly
                for (int i = 0; i < 60; i++)
                {
                    Thread.Sleep(500);
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "Assembly-CSharp")
                        {
                            Thread.Sleep(1500);
                            File.AppendAllText(log, $"[{DateTime.Now:HH:mm:ss}] Found Assembly-CSharp -> attaching via Canvas.willRenderCanvases\n");
                            var bt = typeof(Entrypoint).Assembly.GetType("DandadanMatePlugin.DandadanBootstrap");
                            bt?.GetMethod("AttachViaCanvas", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(log, $"[{DateTime.Now:HH:mm:ss}] WaitAndAttach err: {ex}\n"); } catch { }
            }
        }
    }
}

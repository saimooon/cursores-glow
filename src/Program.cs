using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Cursores a Color")]
[assembly: AssemblyProduct("Cursores a Color")]
[assembly: AssemblyDescription("Cursores de todos los colores para Windows")]
[assembly: AssemblyCompany("Simón Andaur")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace CursoresAColor
{
    static class Program
    {
        /// <summary>
        /// No arguments: the window. Also --instalar ESTILO COLOR, --restaurar and --desinstalar, which show
        /// nothing and answer with the exit code (0 done, 1 error, 2 wrong arguments, 3 nothing to restore).
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0) return Command(args);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(new Installer()));
            return 0;
        }

        static int Command(string[] args)
        {
            try
            {
                var installer = new Installer();
                if (args[0] == "--instalar" && args.Length == 3)
                {
                    Look look = Look.Parse(args[1], args[2]);
                    if (look == null) return 2;
                    installer.Install(look);
                    return 0;
                }
                if (args[0] == "--restaurar" && args.Length == 1) return installer.Restore() ? 0 : 3;
                if (args[0] == "--desinstalar" && args.Length == 1) { installer.Uninstall(); return 0; }
                return 2;
            }
            catch (Exception) { return 1; }
        }
    }
}

using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CursoresGlow
{
    /// <summary>
    /// Adds schemes for the current user only. It never writes to C:\Windows, never touches other schemes, and
    /// keeps a copy of the cursors that were in use before ours so they can come back exactly as they were.
    /// </summary>
    public class Installer
    {
        public const string SchemePrefix = "Cursores Glow - ";
        const string Folder = "CursoresGlow";
        const string SourceValue = "Scheme Source", SizeValue = "CursorBaseSize", SizeSaved = "TamanoGuardado";

        readonly string cursorsKey, ownKey, root, rootInRegistry;
        readonly bool live;

        /// <summary>The real thing: this user's Windows cursors.</summary>
        public Installer() : this(@"Control Panel\Cursors", @"Software\" + Folder,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder),
            @"%LOCALAPPDATA%\" + Folder, true) { }

        /// <summary>For tests: other keys and folder, and Windows is not told to reload.</summary>
        public Installer(string cursorsKey, string ownKey, string root, string rootInRegistry, bool live)
        {
            this.cursorsKey = cursorsKey;
            this.ownKey = ownKey;
            this.root = root;
            this.rootInRegistry = rootInRegistry;
            this.live = live;
        }

        string BackupKey { get { return ownKey + @"\Anterior"; } }

        public bool HasBackup { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(BackupKey)) return k != null; } }

        public bool HasFiles { get { return Directory.Exists(root); } }

        /// <summary>True when any cursor in use is one of ours.</summary>
        public bool InUse
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(cursorsKey))
                {
                    if (k == null) return false;
                    foreach (Role role in Role.All)
                        if (IsOurs(Convert.ToString(k.GetValue(role.Key, "", RegistryValueOptions.DoNotExpandEnvironmentNames)))) return true;
                    return false;
                }
            }
        }

        bool IsOurs(string path)
        {
            return path.StartsWith(rootInRegistry + @"\", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(root + @"\", StringComparison.OrdinalIgnoreCase);
        }

        public void Install(Look look, float scale)
        {
            // Files first: the registry never points at something that is not there yet.
            string dir = Path.Combine(root, look.Slug);
            Directory.CreateDirectory(dir);
            Parallel.ForEach(Role.All, delegate(Role role)
            {
                File.WriteAllBytes(Path.Combine(dir, CursorFile.FileName(role.Key, look)), CursorFile.Build(role.Key, look, scale));
            });

            if (!InUse) SaveBackup();
            else SaveSize();

            var paths = new string[Role.All.Length];
            for (int i = 0; i < paths.Length; i++)
                paths[i] = rootInRegistry + @"\" + look.Slug + @"\" + CursorFile.FileName(Role.All[i].Key, look);

            using (RegistryKey schemes = Registry.CurrentUser.CreateSubKey(cursorsKey + @"\Schemes"))
                schemes.SetValue(look.SchemeName, string.Join(",", paths), RegistryValueKind.ExpandString);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cursorsKey))
            {
                for (int i = 0; i < paths.Length; i++) k.SetValue(Role.All[i].Key, paths[i], RegistryValueKind.ExpandString);
                k.SetValue("", look.SchemeName, RegistryValueKind.String);
                k.SetValue(SourceValue, 1, RegistryValueKind.DWord);
                k.SetValue(SizeValue, PointerSize.Pixels(scale), RegistryValueKind.DWord);
            }
            Reload();
        }

        static string[] BackedUp()
        {
            var names = new string[Role.All.Length + 2];
            for (int i = 0; i < Role.All.Length; i++) names[i] = Role.All[i].Key;
            names[names.Length - 2] = "";
            names[names.Length - 1] = SourceValue;
            return names;
        }

        void SaveBackup()
        {
            Registry.CurrentUser.DeleteSubKeyTree(BackupKey, false);
            using (RegistryKey from = Registry.CurrentUser.CreateSubKey(cursorsKey))
            using (RegistryKey to = Registry.CurrentUser.CreateSubKey(BackupKey)) Copy(from, to, BackedUp());
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(ownKey)) own.DeleteValue(SizeSaved, false);
            SaveSize();
        }

        /// <summary>
        /// The pointer size, once, before we change it. It goes apart because versions up to 1.1 left it alone and
        /// did not copy it: without this mark, going back must not touch it.
        /// </summary>
        void SaveSize()
        {
            using (RegistryKey own = Registry.CurrentUser.CreateSubKey(ownKey))
            {
                if (own.GetValue(SizeSaved) != null) return;
                using (RegistryKey from = Registry.CurrentUser.CreateSubKey(cursorsKey))
                using (RegistryKey to = Registry.CurrentUser.CreateSubKey(BackupKey)) Copy(from, to, new[] { SizeValue });
                own.SetValue(SizeSaved, 1, RegistryValueKind.DWord);
            }
        }

        static void Copy(RegistryKey from, RegistryKey to, string[] names)
        {
            foreach (string name in names)
            {
                object value = from.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (value == null) to.DeleteValue(name, false);
                else to.SetValue(name, value, from.GetValueKind(name));
            }
        }

        /// <summary>Back to the cursors in use before ours. False when there is nothing to go back to.</summary>
        public bool Restore()
        {
            using (RegistryKey from = Registry.CurrentUser.OpenSubKey(BackupKey))
            {
                if (from == null) return false;
                using (RegistryKey to = Registry.CurrentUser.CreateSubKey(cursorsKey))
                using (RegistryKey own = Registry.CurrentUser.CreateSubKey(ownKey))
                {
                    Copy(from, to, BackedUp());
                    if (own.GetValue(SizeSaved) != null) Copy(from, to, new[] { SizeValue });
                }
            }
            Reload();
            return true;
        }

        /// <summary>Removes everything this program added. Cursors the person chose afterwards stay as they are.</summary>
        public void Uninstall()
        {
            if (InUse && !Restore())
                throw new InvalidOperationException("No encontré la copia de tus cursores anteriores. "
                    + "Elige otro esquema en Configuración del mouse y vuelve a intentarlo.");
            using (RegistryKey schemes = Registry.CurrentUser.OpenSubKey(cursorsKey + @"\Schemes", true))
                if (schemes != null)
                    foreach (string name in schemes.GetValueNames())
                        if (name.StartsWith(SchemePrefix, StringComparison.Ordinal)) schemes.DeleteValue(name, false);
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Registry.CurrentUser.DeleteSubKeyTree(ownKey, false);
        }

        void Reload()
        {
            // Only "tell the other programs": with "save to the profile" (1) Windows reloads but answers false.
            const uint setCursors = 0x57, setSize = 0x2029, sendChange = 2;
            if (!live) return;
            if (!SystemParametersInfo(setCursors, 0, IntPtr.Zero, sendChange)) throw new Win32Exception();
            // What Windows Settings itself uses for the pointer size; it is not documented. Where it does not
            // exist the size still applies at the next sign-in, so its answer is not an error.
            int size;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(cursorsKey))
                size = k.GetValue(SizeValue) as int? ?? PointerSize.Base;
            SystemParametersInfo(setSize, 0, new IntPtr(size), sendChange);
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
    }
}

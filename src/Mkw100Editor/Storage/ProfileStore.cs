using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic.FileIO;
using Mkw100Editor.Model;

namespace Mkw100Editor.Storage
{
    /// <summary>Profiles, the last session, the keys and the settings of the program, as JSON files in the user's application data.</summary>
    public sealed class ProfileStore
    {
        private const string Extension = ".json";
        private const string AutomaticUpdates = "automaticUpdates";
        private static readonly string[] ReservedNames =
            ("CON PRN AUX NUL COM1 COM2 COM3 COM4 COM5 COM6 COM7 COM8 COM9 " +
             "LPT1 LPT2 LPT3 LPT4 LPT5 LPT6 LPT7 LPT8 LPT9").Split(' ');

        private readonly string profilesFolder;
        private readonly string sessionFile;
        private readonly string settingsFile;
        private readonly string keysFile;

        public ProfileStore(string folder)
        {
            profilesFolder = Path.Combine(folder, "profiles");
            sessionFile = Path.Combine(folder, "last.json");
            settingsFile = Path.Combine(folder, "settings.json");
            keysFile = Path.Combine(folder, "keys.json");
        }

        /// <summary>Opens the user's store. The first time, it brings over the data of the old MKW100 Programmer.</summary>
        public static ProfileStore OpenDefault()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string folder = Path.Combine(appData, "MKW100 Editor");
            var store = new ProfileStore(folder);
            if (!Directory.Exists(folder)) store.ImportFrom(Path.Combine(appData, "MKW100 Programmer"));
            return store;
        }

        /// <summary>Copies files from an older folder. The old files stay where they are.</summary>
        public void ImportFrom(string oldFolder)
        {
            try
            {
                string oldProfiles = Path.Combine(oldFolder, "profiles");
                Directory.CreateDirectory(profilesFolder);
                if (Directory.Exists(oldProfiles))
                {
                    foreach (string file in Directory.GetFiles(oldProfiles, "*" + Extension))
                        File.Copy(file, Path.Combine(profilesFolder, Path.GetFileName(file)), false);
                }
                string oldSession = Path.Combine(oldFolder, "last.json");
                if (File.Exists(oldSession)) File.Copy(oldSession, sessionFile, false);
            }
            catch (Exception error)
            {
                // The program works without the old data
                if (!IsFileError(error)) throw;
            }
        }

        public IList<string> List()
        {
            try
            {
                if (!Directory.Exists(profilesFolder)) return new string[0];
                return Directory.GetFiles(profilesFolder, "*" + Extension)
                    .Select(Path.GetFileNameWithoutExtension)
                    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                return new string[0];
            }
        }

        /// <summary>Explains what is wrong with a name, or returns null if it is fine.</summary>
        public static string CheckName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Type a name for the profile.";
            if (name.Length > 60) return "Use a shorter name.";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "A name cannot contain \\ / : * ? \" < > |";
            if (name.EndsWith(".", StringComparison.Ordinal)) return "A name cannot end with a dot.";
            if (ReservedNames.Contains(name.Split('.')[0].Trim(), StringComparer.OrdinalIgnoreCase)) return "Windows reserves this name. Use another one.";
            return null;
        }

        /// <summary>The profiles folder. Creates it if needed.</summary>
        public string PrepareFolder() { return Directory.CreateDirectory(profilesFolder).FullName; }

        public bool Exists(string name) { return File.Exists(PathOf(name)); }
        public LightingState Load(string name) { return ProfileFormat.Parse(File.ReadAllText(PathOf(name))); }
        public void Save(string name, LightingState state) { Write(PathOf(name), ProfileFormat.Serialize(state)); }

        /// <summary>Moves the profile to the Recycle Bin.</summary>
        public void Delete(string name)
        {
            FileSystem.DeleteFile(PathOf(name), UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        /// <summary>The lighting from the last time, or null if there is none.</summary>
        public LightingState LoadSession()
        {
            try
            {
                return File.Exists(sessionFile) ? ProfileFormat.Parse(File.ReadAllText(sessionFile)) : null;
            }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                return null;
            }
        }

        public void SaveSession(LightingState state) { Write(sessionFile, ProfileFormat.Serialize(state)); }

        /// <summary>The key setup from the last time, or null if there is none.</summary>
        public KeySetup LoadKeys()
        {
            try
            {
                return File.Exists(keysFile) ? KeySetupFormat.Parse(File.ReadAllText(keysFile)) : null;
            }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                return null;
            }
        }

        public void SaveKeys(KeySetup setup) { Write(keysFile, KeySetupFormat.Serialize(setup)); }

        /// <summary>Whether the program looks for updates by itself. It does, unless the user turned it off.</summary>
        public bool LoadAutomaticUpdates()
        {
            try
            {
                if (!File.Exists(settingsFile)) return true;
                var settings = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(settingsFile)) as IDictionary<string, object>;
                object value;
                return settings == null || !settings.TryGetValue(AutomaticUpdates, out value) || !false.Equals(value);
            }
            catch (Exception error)
            {
                if (!IsFileError(error) && !(error is ArgumentException) && !(error is InvalidOperationException)) throw;
                return true;
            }
        }

        public void SaveAutomaticUpdates(bool automatic)
        {
            Write(settingsFile, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { AutomaticUpdates, automatic } }));
        }

        private string PathOf(string name) { return Path.Combine(profilesFolder, name + Extension); }

        // Writes next to the target first, so a crash cannot leave a half-written file
        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }

        /// <summary>Problems with files that the program reports instead of crashing.</summary>
        public static bool IsFileError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is FormatException
                || error is System.Security.SecurityException || error is OperationCanceledException;
        }
    }
}

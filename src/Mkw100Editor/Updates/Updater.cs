using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using Mkw100Editor.Storage;

namespace Mkw100Editor.Updates
{
    /// <summary>Finds a newer version of the program and puts it in the place of the current one.</summary>
    public sealed class Updater
    {
        private const string ProductName = "MKW100 Editor";

        private readonly IReleaseSource source;
        private readonly Version current;

        public Updater(IReleaseSource source, Version current, string programFile)
        {
            this.source = source;
            this.current = GitHubReleases.Complete(current);
            ProgramFile = programFile;
        }

        /// <summary>The updater for the program that is running.</summary>
        public static Updater ForThisProgram()
        {
            Assembly program = typeof(Updater).Assembly;
            return new Updater(new GitHubReleases(), program.GetName().Version, program.Location);
        }

        public string ProgramFile { get; private set; }
        public string CurrentName { get { return current.ToString(3); } }

        private string NewFile { get { return ProgramFile + ".new"; } }
        private string OldFile { get { return ProgramFile + ".old"; } }

        /// <summary>The newest release if it is newer than this program, or null.</summary>
        public Release FindUpdate()
        {
            Release latest = source.FindLatest();
            return latest != null && latest.Version > current ? latest : null;
        }

        /// <summary>Downloads the program of a release and checks that it arrived unchanged.</summary>
        public byte[] Download(Release release)
        {
            byte[] program = source.Download(release);
            using (SHA256 sha = SHA256.Create())
            {
                string hash = string.Concat(sha.ComputeHash(program).Select(b => b.ToString("x2")));
                if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new UpdateException("The download is damaged. Try again.");
            }
            return program;
        }

        /// <summary>
        /// Puts the new program in place. Windows lets a running program be renamed but not overwritten,
        /// so the current file moves aside and the new version deletes it when it starts.
        /// </summary>
        public void Install(Release release, byte[] program)
        {
            try
            {
                File.WriteAllBytes(NewFile, program);

                // With a wrong version inside, the program would offer the same update again and again
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(NewFile);
                var inside = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
                if (info.ProductName != ProductName || inside != release.Version)
                    throw new UpdateException("The download is not MKW100 Editor " + release.Name + ".");

                File.Delete(OldFile);
                File.Move(ProgramFile, OldFile);
                try
                {
                    File.Move(NewFile, ProgramFile);
                }
                catch
                {
                    File.Move(OldFile, ProgramFile);
                    throw;
                }
            }
            catch (Exception error)
            {
                TryDelete(NewFile);
                if (error is UnauthorizedAccessException)
                    throw new UpdateException("Windows does not let the editor change its own folder. Move the program to another folder, or download the new version from the project page.", error);
                if (error is UpdateException || !ProfileStore.IsFileError(error)) throw;
                throw new UpdateException("The new version could not be put in place. " + error.Message, error);
            }
        }

        /// <summary>Deletes the previous version after an update. It can take a moment until that one has closed.</summary>
        public void CleanUp()
        {
            for (int attempt = 0; attempt < 20 && !TryDelete(OldFile); attempt++) Thread.Sleep(500);
        }

        private static bool TryDelete(string file)
        {
            try
            {
                File.Delete(file);
                return true;
            }
            catch (Exception error)
            {
                if (!ProfileStore.IsFileError(error)) throw;
                return false;
            }
        }
    }
}

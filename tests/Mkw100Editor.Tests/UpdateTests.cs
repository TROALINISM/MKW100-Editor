using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mkw100Editor.Updates;

namespace Mkw100Editor.Tests
{
    /// <summary>Releases without the internet.</summary>
    internal sealed class FakeReleases : IReleaseSource
    {
        private int checks;

        public volatile Release Latest;
        public volatile byte[] Program;
        public volatile string Problem;
        public int Checks { get { return checks; } }

        /// <summary>Offers the program that was just built, as if it were newer.</summary>
        public static FakeReleases WithThisProgram()
        {
            byte[] program = File.ReadAllBytes(typeof(Updater).Assembly.Location);
            string hash;
            using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(program)).Replace("-", "");
            return new FakeReleases
            {
                Program = program,
                Latest = new Release { Version = typeof(Updater).Assembly.GetName().Version, Url = "", Sha256 = hash }
            };
        }

        public Release FindLatest()
        {
            Interlocked.Increment(ref checks);
            if (Problem != null) throw new UpdateException(Problem);
            return Latest;
        }

        public byte[] Download(Release release)
        {
            if (Problem != null) throw new UpdateException(Problem);
            return Program;
        }
    }

    internal static class UpdateTests
    {
        private const string Page = "https://github.com/TROALINISM/MKW100-Editor/releases/download/v1.2.0/";

        private static string Answer(string tag, string name, string url, string digest)
        {
            return "{\"tag_name\":\"" + tag + "\",\"assets\":[{\"name\":\"notes.txt\"},{\"name\":\"" + name +
                "\",\"browser_download_url\":\"" + url + "\",\"digest\":" + digest + "}]}";
        }

        public static void ReadsTheAnswerOfGitHub()
        {
            Release release = GitHubReleases.Parse(Answer("v1.2.0", "MKW100.Editor.exe", Page + "MKW100.Editor.exe", "\"sha256:ab12\""));
            Check.Equal(new Version(1, 2, 0, 0), release.Version, "version");
            Check.Equal("1.2.0", release.Name, "name");
            Check.Equal(Page + "MKW100.Editor.exe", release.Url, "address");
            Check.Equal("ab12", release.Sha256, "hash");
            Check.True(GitHubReleases.Parse("{\"tag_name\":\"v1.2.0\",\"assets\":[]}") == null, "no program yet");
        }

        public static void RefusesOddAnswers()
        {
            foreach (string text in new[]
            {
                "", "<html>", "[]", "null", "{}",
                Answer("latest", "a.exe", Page + "a.exe", "\"sha256:ab\""),
                Answer("v1.2.0", "a.exe", "https://example.com/a.exe", "\"sha256:ab\""),
                Answer("v1.2.0", "a.exe", Page + "a.exe", "null")
            })
                Check.Throws<UpdateException>(() => GitHubReleases.Parse(text));
        }

        public static void OnlyNewerVersionsAreUpdates()
        {
            var releases = new FakeReleases();
            var updater = new Updater(releases, new Version(1, 1, 0, 0), null);
            Check.True(updater.FindUpdate() == null, "no release");
            foreach (string tag in new[] { "v1.0.0", "v1.1", "v1.1.0", "v0.9.9" })
            {
                releases.Latest = new Release { Version = GitHubReleases.ParseVersion(tag) };
                Check.True(updater.FindUpdate() == null, tag + " is not newer");
            }
            foreach (string tag in new[] { "v1.1.1", "v1.2", "v1.10.0", "2.0.0" })
            {
                releases.Latest = new Release { Version = GitHubReleases.ParseVersion(tag) };
                Check.True(updater.FindUpdate() != null, tag + " is newer");
            }
        }

        public static void InstallReplacesTheProgram()
        {
            using (var folder = new TemporaryFolder())
            {
                string program = Path.Combine(folder.Path, "My editor.exe");
                File.WriteAllText(program, "old version");
                FakeReleases releases = FakeReleases.WithThisProgram();
                var updater = new Updater(releases, new Version(1, 0), program);

                updater.Install(releases.Latest, updater.Download(releases.Latest));
                Check.True(File.ReadAllBytes(program).SequenceEqual(releases.Program), "new version");
                Check.Equal("old version", File.ReadAllText(program + ".old"), "old version is kept until the restart");
                updater.CleanUp();
                Check.Equal(1, Directory.GetFiles(folder.Path).Length, "files left");
            }
        }

        public static void BadDownloadsChangeNothing()
        {
            using (var folder = new TemporaryFolder())
            {
                string program = Path.Combine(folder.Path, "Editor.exe");
                File.WriteAllText(program, "old version");
                FakeReleases releases = FakeReleases.WithThisProgram();
                var updater = new Updater(releases, new Version(1, 0), program);
                byte[] good = releases.Program;

                releases.Program = good.Take(good.Length - 1).ToArray();
                Check.Throws<UpdateException>(() => updater.Download(releases.Latest));
                Check.Throws<UpdateException>(() => updater.Install(releases.Latest, new byte[] { 1, 2, 3 }));
                var other = new Release { Version = new Version(9, 0, 0, 0), Sha256 = releases.Latest.Sha256 };
                Check.Throws<UpdateException>(() => updater.Install(other, good));

                // Something holds the program file, so that it cannot move
                using (File.Open(program, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Check.Throws<UpdateException>(() => updater.Install(releases.Latest, good));

                Check.Equal("old version", File.ReadAllText(program), "program");
                Check.Equal(1, Directory.GetFiles(folder.Path).Length, "files left");
            }
        }
    }
}

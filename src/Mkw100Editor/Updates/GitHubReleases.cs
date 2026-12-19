using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace Mkw100Editor.Updates
{
    /// <summary>An update that did not work, with a message for the user.</summary>
    public sealed class UpdateException : Exception
    {
        public UpdateException(string message) : base(message) { }
        public UpdateException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>A published version of the program.</summary>
    public sealed class Release
    {
        public Version Version;
        public string Url;
        public string Sha256;

        /// <summary>The version as people write it, such as 1.1.0.</summary>
        public string Name { get { return Version.ToString(3); } }
    }

    public interface IReleaseSource
    {
        /// <summary>The newest release, or null if there is none.</summary>
        Release FindLatest();
        byte[] Download(Release release);
    }

    /// <summary>Reads the releases of this project from GitHub. Sends nothing but the request itself.</summary>
    public sealed class GitHubReleases : IReleaseSource
    {
        private const string Latest = "https://api.github.com/repos/TROALINISM/MKW100-Editor/releases/latest";
        private const string DownloadPrefix = "https://github.com/TROALINISM/MKW100-Editor/releases/download/";
        private const string DigestPrefix = "sha256:";
        private const int TimeoutMilliseconds = 15000;
        private const int MaximumSize = 50 * 1024 * 1024;

        public Release FindLatest()
        {
            byte[] answer = Get(Latest, "application/vnd.github+json");
            return answer == null ? null : Parse(Encoding.UTF8.GetString(answer));
        }

        public byte[] Download(Release release)
        {
            byte[] program = Get(release.Url, "application/octet-stream");
            if (program == null) throw new UpdateException("The download is not on GitHub any more. Try again later.");
            return program;
        }

        internal static Release Parse(string json)
        {
            try
            {
                var root = new JavaScriptSerializer().DeserializeObject(json) as IDictionary<string, object>;
                Version version = root == null ? null : ParseVersion(Text(root, "tag_name"));
                if (version == null) throw Unexpected(null);

                object list;
                root.TryGetValue("assets", out list);
                IDictionary<string, object> program = (list as IEnumerable ?? new object[0])
                    .OfType<IDictionary<string, object>>()
                    .FirstOrDefault(asset => Text(asset, "name").EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                // A release can be on the page for a moment before its program is uploaded
                if (program == null) return null;

                string url = Text(program, "browser_download_url");
                string digest = Text(program, "digest");
                if (!url.StartsWith(DownloadPrefix, StringComparison.OrdinalIgnoreCase)
                    || !digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase)) throw Unexpected(null);
                return new Release { Version = version, Url = url, Sha256 = digest.Substring(DigestPrefix.Length) };
            }
            catch (ArgumentException error)
            {
                throw Unexpected(error);
            }
            catch (InvalidOperationException error)
            {
                throw Unexpected(error);
            }
        }

        /// <summary>Reads a tag such as v1.2 or v1.2.3. Returns null for anything else.</summary>
        internal static Version ParseVersion(string tag)
        {
            Version version;
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out version)) return null;
            return Complete(version);
        }

        /// <summary>Fills in missing parts, because .NET finds 1.1 older than 1.1.0.</summary>
        internal static Version Complete(Version version)
        {
            return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
        }

        private static string Text(IDictionary<string, object> values, string name)
        {
            object value;
            values.TryGetValue(name, out value);
            return value as string ?? "";
        }

        private static UpdateException Unexpected(Exception inner)
        {
            return new UpdateException("GitHub sent an answer that the editor does not understand.", inner);
        }

        // Returns null if the page does not exist
        private static byte[] Get(string url, string accept)
        {
            // Zero means that Windows chooses, which is best. Otherwise make sure that TLS 1.2 is allowed.
            if (ServicePointManager.SecurityProtocol != 0) ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "MKW100-Editor";
                request.Accept = accept;
                request.Timeout = TimeoutMilliseconds;
                request.ReadWriteTimeout = TimeoutMilliseconds;
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (var content = new MemoryStream())
                {
                    var buffer = new byte[81920];
                    int count;
                    while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        content.Write(buffer, 0, count);
                        if (content.Length > MaximumSize) throw new UpdateException("The download is larger than it should be.");
                    }
                    return content.ToArray();
                }
            }
            catch (WebException error)
            {
                var response = error.Response as HttpWebResponse;
                if (response == null) throw new UpdateException("GitHub cannot be reached. Check your internet connection.", error);
                using (response)
                {
                    if (response.StatusCode == HttpStatusCode.NotFound) return null;
                    // GitHub allows a limited number of requests per hour from one address
                    if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                        throw new UpdateException("GitHub wants fewer requests from your connection. Try again in an hour.", error);
                    throw new UpdateException("GitHub has a problem right now. Try again later.", error);
                }
            }
            catch (IOException error)
            {
                throw new UpdateException("The connection to GitHub broke. Try again.", error);
            }
        }
    }
}

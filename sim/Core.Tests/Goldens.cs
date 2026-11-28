using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The goldens (R6), as the Godot game's tests/unit/goldens.gd keeps them: text a test
    /// works out — a match's transcript, a run of digests — held to
    /// sim/Core.Tests/Golden/NAME.OS-ARCH.txt. Recorded per platform: a build agrees with
    /// itself on one platform (D4), not across them — the maths library under Math is the
    /// platform's own.
    ///
    /// Whenever this platform has no golden, or the text is not its golden, the text is
    /// printed whole: base64 between two marker lines that name the file and give its size
    /// and SHA-256 —
    ///   golden NAME.PLATFORM.txt begin BYTES SHA256
    ///   …base64, Line characters a line…
    ///   golden NAME.PLATFORM.txt end
    /// so a CI run's log carries CI's goldens, and a local run this machine's
    /// (tools/goldens.py writes them from either).
    /// </summary>
    public static class Goldens
    {
        /// <summary>The base64's characters a line, as MIME has them.</summary>
        public const int Line = 76;

        public static string Dir => Path.Combine(Path.GetDirectoryName(TestData.Root)!, "sim", "Core.Tests", "Golden");

        /// <summary>This platform as the goldens' file names spell it: linux-x86_64, macos-arm64, …</summary>
        public static string Platform()
        {
            string os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "windows"
                : (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macos" : "linux");
            string arch;
            switch (RuntimeInformation.ProcessArchitecture)
            {
                case Architecture.X64:
                    arch = "x86_64";
                    break;
                case Architecture.Arm64:
                    arch = "arm64";
                    break;
                default:
                    arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
                    break;
            }

            return os + "-" + arch;
        }

        /// <summary>The file a golden's text is recorded in for this platform.</summary>
        public static string FileOf(string golden)
        {
            return golden + "." + Platform() + ".txt";
        }

        /// <summary>
        /// Holds a text to a golden's file for this platform: equal when recorded, pending
        /// when this platform has none (what names it in the message). Short of
        /// equal, it prints the text for tools/goldens.py. True when there was a golden to
        /// compare with.
        /// </summary>
        public static bool Check(string golden, string text, string what)
        {
            string file = FileOf(golden);
            string path = Path.Combine(Dir, file);
            if (!File.Exists(path))
            {
                Show(file, text);
                TestContext.Out.WriteLine(
                    "pending: no " + what + " recorded for " + Platform() + ": make goldens writes it");
                return false;
            }

            string recorded = File.ReadAllText(path, Encoding.UTF8);
            if (text != recorded)
            {
                Show(file, text);
            }

            Assert.That(text, Is.EqualTo(recorded), file + ": tools/goldens.py records it again");
            return true;
        }

        /// <summary>Prints a text between the markers that name a file.</summary>
        public static void Show(string file, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            string encoded = Convert.ToBase64String(bytes);
            StringBuilder hash = new StringBuilder();
            using (SHA256 sha = SHA256.Create())
            {
                foreach (byte part in sha.ComputeHash(bytes))
                {
                    hash.Append(part.ToString("x2"));
                }
            }

            TestContext.Progress.WriteLine("golden " + file + " begin " + bytes.Length + " " + hash);
            for (int at = 0; at < encoded.Length; at += Line)
            {
                TestContext.Progress.WriteLine(encoded.Substring(at, Math.Min(Line, encoded.Length - at)));
            }

            TestContext.Progress.WriteLine("golden " + file + " end");
        }
    }
}

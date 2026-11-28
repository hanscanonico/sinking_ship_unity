using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The goldens (R6), as the Godot game's tests/unit/goldens.gd keeps them: text a test
    /// works out — a match's transcript, a run of digests — held to
    /// sim/Core.Tests/Golden/NAME.txt. One file for every platform and runtime, where the
    /// Godot game keeps one a platform: the sim's maths is its own (ExactMath), so Windows,
    /// Linux and the editor's Mono work out the same text, and a platform that does not
    /// fails here (docs/porting.md, One answer on every machine).
    ///
    /// Whenever a golden is not recorded, or the text is not the golden, the text is
    /// printed whole: base64 between two marker lines that name the file and give its size
    /// and SHA-256 —
    ///   golden NAME.txt begin BYTES SHA256
    ///   …base64, Line characters a line…
    ///   golden NAME.txt end
    /// so a run's log carries what that machine worked out, CI's as a local one's
    /// (tools/goldens.py writes the files from either).
    /// </summary>
    public static class Goldens
    {
        /// <summary>The base64's characters a line, as MIME has them.</summary>
        public const int Line = 76;

        public static string Dir => Path.Combine(Path.GetDirectoryName(TestData.Root)!, "sim", "Core.Tests", "Golden");

        /// <summary>The file a golden's text is recorded in.</summary>
        public static string FileOf(string golden)
        {
            return golden + ".txt";
        }

        /// <summary>
        /// Holds a text to a golden's file: equal when recorded, pending when there is
        /// none (what names it in the message). Short of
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
                    "pending: no " + what + " recorded: make goldens writes it");
                return false;
            }

            string recorded = File.ReadAllText(path, Encoding.UTF8);
            if (text != recorded)
            {
                Show(file, text);
            }

            Assert.That(text, Is.EqualTo(recorded), file + ": the same on every platform (make goldens records it again, where the change is meant)");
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

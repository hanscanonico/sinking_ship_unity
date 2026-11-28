using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Every number written in Data/, read as the sim's JSON reader reads one (double.Parse
    /// under the invariant culture), is the same double on every platform and runtime: a
    /// file a line — its path, how many numbers it writes and a SHA-256 of their bits in the
    /// order written — held to sim/Core.Tests/Golden/data_numbers.txt, which the editor's
    /// Mono works again (Assets/Tests/EditMode/MonoMatchTests). A runtime whose reader rounds
    /// a number another way (they have: docs/porting.md, One answer on every machine) fails
    /// here and names the file. New data records it again with `make goldens`.
    /// </summary>
    public class DataNumbersTests
    {
        /// <summary>A number as JSON writes one; a run of digits inside a name is read too, and does no harm.</summary>
        private static readonly Regex Number = new Regex(@"-?[0-9]+(\.[0-9]+)?([eE][+-]?[0-9]+)?", RegexOptions.CultureInvariant);

        [Test]
        [Category("Golden")]
        public void EveryNumberOfTheDataIsReadTheSameOnEveryRuntime()
        {
            string text = Told(TestData.Root);
            Assert.That(text.Split('\n').Length, Is.GreaterThan(40), "the data's files");
            Assert.That(Goldens.Check("data_numbers", text, "table of the data's numbers"), Is.True, "the table is recorded");
        }

        /// <summary>The table: MonoMatchTests works it the same way.</summary>
        public static string Told(string dataRoot)
        {
            List<string> files = new List<string>();
            foreach (string path in Directory.GetFiles(dataRoot, "*.json", SearchOption.AllDirectories))
            {
                files.Add(path.Substring(dataRoot.Length).Replace('\\', '/').TrimStart('/'));
            }

            files.Sort(StringComparer.Ordinal);
            StringBuilder told = new StringBuilder();
            using (SHA256 hashing = SHA256.Create())
            {
                foreach (string file in files)
                {
                    MatchCollection numbers = Number.Matches(File.ReadAllText(Path.Combine(dataRoot, file), Encoding.UTF8));
                    byte[] bits = new byte[numbers.Count * 8];
                    for (int i = 0; i < numbers.Count; i++)
                    {
                        long read = BitConverter.DoubleToInt64Bits(
                            double.Parse(numbers[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture));
                        for (int part = 0; part < 8; part++)
                        {
                            bits[(i * 8) + part] = (byte)(read >> (8 * part));
                        }
                    }

                    told.Append(file).Append(' ').Append(numbers.Count.ToString(CultureInfo.InvariantCulture)).Append(' ');
                    foreach (byte part in hashing.ComputeHash(bits))
                    {
                        told.Append(part.ToString("x2", CultureInfo.InvariantCulture));
                    }

                    told.Append('\n');
                }
            }

            return told.ToString();
        }
    }
}

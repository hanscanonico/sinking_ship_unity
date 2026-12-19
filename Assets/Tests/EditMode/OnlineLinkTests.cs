using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/online/test_online_link.gd, its native half: the flags
    /// and the Online screen name a server, a room and a player, and every part is hostile
    /// input — a problem shown, never a connection. The page's half waits for a web build.
    /// </summary>
    public sealed class OnlineLinkTests
    {
        private static ServerRules Rules()
        {
            return ServerRules.LoadDefault(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data"));
        }

        [Test]
        public void AServerAddressIsPlain()
        {
            foreach (string good in new[]
            {
                "ws://127.0.0.1:47923", "wss://ship.example.org/ws", "ws://localhost:8080/ws",
                "wss://xn--bcher-kva.example/a_b/c.d~e-f", "ws://10.0.0.255/", "ws://0.0.0.0:1", "ws://a:65535",
            })
            {
                Assert.That(OnlineLink.IsServerUrl(good), Is.True, good);
            }

            foreach (string bad in new[]
            {
                "WS://ship.example.org/ws", "Wss://ship.example.org/ws", "data:text/html,x", "ws://-/ws",
                "ws://-ship.example.org/ws", "ws://ship-.example.org/ws", "ws://ship.-example.org/ws",
                "ws://ship.example.org./ws", "ws://.ship.example.org/ws", "ws://ship..example.org/ws", "ws://.../ws",
                "ws://" + new string('a', 64) + ".example.org/ws", "ws://ship.example.org/../ws", "ws://ship.example.org/ws/..",
                "ws://ship.example.org/./ws", "ws://0x7f000001/ws", "ws://0x7f.0.0.1/ws", "ws://0177.0.0.1/ws",
                "ws://2130706433/ws", "ws://127.1/ws", "ws://1.2.3.256/ws", "ws://1.2.3.4.5/ws", "ws://ship.example.0x10/ws",
                "ws://ship.example.org:0/ws", "ws://ship.example.org:+80/ws", "ws://ship.example.org:-80/ws",
                "ws://ship.example.org:65536/ws", "ws://ship.example.org\\@eve.example.net/ws", "ws://ship\\.example.org/ws",
                "ws://ship .example.org/ws", "ws://ship.example.org /ws", "ws://ship\t.example.org/ws", "ws://ship\n.example.org/ws",
                "ws://ship\u0001.example.org/ws", "ws://ship\u007f.example.org/ws",
            })
            {
                Assert.That(OnlineLink.IsServerUrl(bad), Is.False, bad + " is refused");
            }
        }

        [Test]
        public void TheNativeFlagsAreChecked()
        {
            ServerRules rules = Rules();
            OnlineLink good = OnlineLink.FromArgs(MatchArguments.Parse(new[] { "--connect=ws://127.0.0.1:47923", "--room=abcd", "--name=Bea" }), rules);
            Assert.That(good.Wanted, Is.True);
            Assert.That(good.Problems, Is.Empty);
            Assert.That(good.Room, Is.EqualTo("ABCD"));
            Assert.That(good.ServerUrl, Is.EqualTo("ws://127.0.0.1:47923"));
            foreach (string[] flags in new[]
            {
                new[] { "--connect=http://127.0.0.1:47923", "--create" },
                new[] { "--connect=ws://127.0.0.1:47923" },
                new[] { "--connect=ws://127.0.0.1:47923", "--create", "--name=<b>" },
            })
            {
                Assert.That(OnlineLink.FromArgs(MatchArguments.Parse(flags), rules).Problems, Is.Not.Empty, string.Join(" ", flags));
            }

            Assert.That(OnlineLink.FromArgs(MatchArguments.Parse(new[] { "--seed=1701" }), rules).Wanted, Is.False);
        }

        [Test]
        public void TheOnlineScreensLinksAreCheckedTheSame()
        {
            ServerRules rules = Rules();
            OnlineLink made = OnlineLink.FromMenu("ws://127.0.0.1:47923", false, "kxrt", " Bea ", rules);
            Assert.That(made.Problems, Is.Empty);
            Assert.That(made.Wanted, Is.True);
            Assert.That(made.Room, Is.EqualTo("KXRT"));
            Assert.That(made.PlayerName, Is.EqualTo("Bea"));
            OnlineLink creating = OnlineLink.FromMenu("ws://127.0.0.1:47923", true, "KXRT", "Bea", rules);
            Assert.That(creating.Problems, Is.Empty, "a code beside Create is no problem");
            Assert.That(creating.Room, Is.Empty);
            OnlineLink quick = OnlineLink.FromMenu("ws://127.0.0.1:47923", false, "KX", "Bea", rules, true);
            Assert.That(quick.Problems, Is.Empty, "a quick game names no room");
            Assert.That(quick.Quick && !quick.Create, Is.True);
            Assert.That(quick.Room, Is.Empty, "the code typed is left out");
            Assert.That(OnlineLink.FromMenu("ws://127.0.0.1:47923", false, "", "<b>", rules, true).Problems, Is.Not.Empty, "its name is checked all the same");
            Assert.That(OnlineLink.FromMenu("http://127.0.0.1:47923", true, "", "Bea", rules).Problems, Is.Not.Empty);
            Assert.That(OnlineLink.FromMenu("ws://127.0.0.1:47923", false, "KXR", "Bea", rules).Problems, Is.Not.Empty);
            Assert.That(OnlineLink.FromMenu("ws://127.0.0.1:47923", false, "KXRT", "<b>", rules).Problems, Is.Not.Empty);
        }

        [Test]
        public void ARefusedNameIsToldNotLeftToTheOneRemembered()
        {
            // #377: a guest launched with NAME=Jérôme joined as the remembered name plus " 2",
            // its refused name taken for none given.
            ServerRules rules = Rules();
            OnlineLink accented = OnlineLink.FromArgs(MatchArguments.Parse(new[] { "--connect=ws://127.0.0.1:47923", "--create", "--name=Jérôme" }), rules);
            Assert.That(accented.NameGiven, Is.True);
            Assert.That(accented.PlayerName, Is.Empty);
            Assert.That(accented.Problems, Is.Not.Empty);
            OnlineLink nameless = OnlineLink.FromArgs(MatchArguments.Parse(new[] { "--connect=ws://127.0.0.1:47923", "--create" }), rules);
            Assert.That(nameless.NameGiven, Is.False, "no name given plays under the one remembered");
            Assert.That(OnlineLink.FromMenu("ws://127.0.0.1:47923", true, "", "   ", rules).NameGiven, Is.False);
            Assert.That(OnlineLink.FromMenu("ws://127.0.0.1:47923", true, "", " Bea ", rules).NameGiven, Is.True);
        }

        [Test]
        public void TheNameRuleIsTheServers()
        {
            ServerRules rules = Rules();
            string rule = OnlineLink.NameRule(rules);
            Assert.That(rule, Does.Contain(rules.NameLength.ToString()));
            foreach (char mark in ServerRules.NamePunctuation.Trim())
            {
                Assert.That(rule, Does.Contain(mark.ToString()));
                Assert.That(rules.CleanName("A" + mark + "B"), Is.EqualTo("A" + mark + "B"), mark + " is taken");
            }
        }

        [Test]
        public void TheFirstServerIsTheReleasesOrThisMachines()
        {
            ServerRules rules = Rules();
            Assert.That(OnlineLink.FirstServer(rules), Is.EqualTo(rules.DefaultServerUrl), "the shipped rules name a public server");
            ServerRules bare = rules.Copy();
            bare.DefaultServerUrl = "http://nowhere";
            Assert.That(OnlineLink.FirstServer(bare), Is.EqualTo("ws://127.0.0.1:" + rules.Port));
            Assert.That(OnlineLink.OwnServer(rules), Is.EqualTo("ws://127.0.0.1:" + rules.Port), "what the Online screen offers first");
        }
    }
}

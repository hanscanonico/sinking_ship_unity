using System.Net;
using NUnit.Framework;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The sockets a server holds (Admission, the Rust port's ADR 0129): so many in all, so
    /// many from one address but loopback, each counted out when it goes.
    /// </summary>
    public class AdmissionTests
    {
        private static readonly IPAddress Home = IPAddress.Parse("203.0.113.7");
        private static readonly IPAddress Neighbour = IPAddress.Parse("198.51.100.20");

        [Test]
        public void AnAddressHoldsARoomsWorthOfSockets()
        {
            Admission admission = new Admission(16, 3);
            for (int each = 0; each < 3; each++)
            {
                Assert.That(admission.Admit(Home), Is.True, "socket " + each);
            }

            Assert.That(admission.Admit(Home), Is.False, "a fourth from the same address");
            Assert.That(admission.Admit(Neighbour), Is.True, "another address is its own");
            Assert.That(admission.Open, Is.EqualTo(4), "the one turned away counts nothing");
            admission.Release(Home);
            Assert.That(admission.Admit(Home), Is.True, "one gone makes room for one");
            Assert.That(admission.Admit(Home), Is.False);
        }

        [Test]
        public void NoMoreThanTheMostAreHeldAndLoopbackOnlyByThat()
        {
            Admission admission = new Admission(5, 2);
            for (int each = 0; each < 4; each++)
            {
                Assert.That(admission.Admit(IPAddress.Loopback), Is.True, "loopback past the address's 2: socket " + each);
            }

            Assert.That(admission.Admit(IPAddress.IPv6Loopback), Is.True);
            Assert.That(admission.Admit(Neighbour), Is.False, "past the most, any address");
            Assert.That(admission.Admit(IPAddress.Loopback), Is.False, "loopback too");
            admission.Release(IPAddress.Loopback);
            Assert.That(admission.Admit(Neighbour), Is.True);
            Assert.That(admission.Open, Is.EqualTo(5));
        }

        [Test]
        public void ASocketOfNoKnownAddressIsHeldToTheMostAlone()
        {
            Admission admission = new Admission(2, 1);
            Assert.That(admission.Admit(null), Is.True);
            Assert.That(admission.Admit(null), Is.True);
            Assert.That(admission.Admit(null), Is.False);
            admission.Release(null);
            Assert.That(admission.Open, Is.EqualTo(1));
        }
    }
}

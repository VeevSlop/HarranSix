// Local adapter test only. One pinned DLCoop.Relay instance and five simulated
// addresses per trial. No game calls, game messages, or remote server traffic.
// Build with /r:System.IO.Compression.dll src\Release.cs tests\RelayTests.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HarranSix
{
    internal static class RelayTests
    {
        const int HeaderLength = 20;
        const byte Join = 1, Welcome = 2, Claim = 4, Slot = 5, ReleaseSlot = 6,
            KeepAlive = 7, Roster = 8, Data = 9, Bye = 10;
        const ulong TestSession = 42;
        const string TestCode = "local-qa";
        static readonly int[] Ports = { 20101, 20111 };

        static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidDataException("Relay test failed at " + description);
        }

        static IPEndPoint Endpoint(int slot, int port)
        {
            return new IPEndPoint(IPAddress.Parse("127.0.0." + (slot + 1)), port);
        }

        static UdpClient Bind(IPEndPoint endpoint)
        {
            var socket = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                socket.ExclusiveAddressUse = true;
                socket.Client.ReceiveTimeout = 4000;
                socket.Client.Bind(endpoint);
                return socket;
            }
            catch { socket.Close(); throw; }
        }

        static IPEndPoint[] Listeners()
        {
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners()
                .Where(e => Ports.Contains(e.Port)).ToArray();
        }

        static void RequireFreePorts()
        {
            if (Listeners().Length != 0)
                throw new InvalidOperationException("UDP 20101 or 20111 already in use. Stopping.");
            foreach (int player in Enumerable.Range(0,6))
                foreach (int port in Ports)
                    using (Bind(Endpoint(player,port))) { }
        }

        static void WaitForRoster(int advertised)
        {
            var expected = new HashSet<IPEndPoint>();
            for (int player = 0; player < 6; ++player)
                if ((advertised & (1 << player)) != 0)
                    foreach (int port in Ports) expected.Add(Endpoint(player,port));
            var timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < 3000)
            {
                var actual = Listeners();
                Check(actual.All(expected.Contains) || actual.All(e => IPAddress.IsLoopback(e.Address)), "local endpoints only");
                if (expected.SetEquals(actual)) return;
                Thread.Sleep(20);
            }
            throw new TimeoutException("Timed out waiting for the local relay endpoints. Stopping.");
        }

        // Minimal DLCoop relay v2 envelope. Bodies contain only test strings
        // or simulated slot maps. UDP traffic stays on loopback.
        static byte[] Frame(byte kind, int bodyLength = 0)
        {
            byte[] bytes = new byte[HeaderLength + bodyLength];
            Encoding.ASCII.GetBytes("DLR1").CopyTo(bytes,0);
            bytes[4] = kind;
            BitConverter.GetBytes(TestSession).CopyTo(bytes,12);
            return bytes;
        }

        static byte[] Receive(UdpClient server, ref IPEndPoint client, byte expected)
        {
            IPEndPoint sender = null;
            for (int attempt = 0; attempt < 4; ++attempt)
            {
                byte[] packet = server.Receive(ref sender);
                Check(IPAddress.IsLoopback(sender.Address) && (client == null || client.Equals(sender)), "loopback sender");
                client = sender;
                Check(packet.Length >= HeaderLength && Encoding.ASCII.GetString(packet,0,4) == "DLR1", "test framing");
                if (expected != Join)
                    Check(BitConverter.ToUInt64(packet,12) == TestSession, "test session");
                if (packet[4] == KeepAlive) continue;
                Check(packet[4] == expected, "expected relay frame " + expected + ", received " + packet[4]);
                return packet;
            }
            throw new TimeoutException("Only keepalives received.");
        }

        static IPEndPoint Handshake(UdpClient server, int slot)
        {
            IPEndPoint client = null;
            byte[] join = Receive(server,ref client,Join);
            Check(join[7] == 2 && Encoding.ASCII.GetString(join,HeaderLength,join.Length - HeaderLength) == TestCode,
                "v2 local invitation");
            byte[] hello = Frame(Welcome);
            server.Send(hello,hello.Length,client);
            byte[] claim = Receive(server,ref client,Claim);
            byte[] assigned = Frame(Slot);
            assigned[5] = (byte)slot;
            assigned[7] = claim[7];
            server.Send(assigned,assigned.Length,client);
            return client;
        }

        static void Advertise(UdpClient server, IPEndPoint client, int slot, int mask)
        {
            byte[] roster = Frame(Roster,16);
            BitConverter.GetBytes((ulong)mask).CopyTo(roster,HeaderLength);
            BitConverter.GetBytes(1UL << slot).CopyTo(roster,HeaderLength + 8);
            server.Send(roster,roster.Length,client);
            WaitForRoster(mask);
        }

        static void RoundTrip(UdpClient server, IPEndPoint client, UdpClient caller, int slot, int peer, int port)
        {
            int ownPort = ((IPEndPoint)caller.Client.LocalEndPoint).Port;
            string label = slot + "/" + ownPort + " to " + peer + "/" + port;
            byte[] outgoing = Encoding.ASCII.GetBytes("LOCAL TEST " + label);
            var remote = Endpoint(peer,port);
            caller.Send(outgoing,outgoing.Length,remote);
            byte[] data = Receive(server,ref client,Data);
            Check(data[5] == slot && data[6] == peer && BitConverter.ToUInt16(data,8) == ownPort &&
                BitConverter.ToUInt16(data,10) == port && data.Skip(HeaderLength).SequenceEqual(outgoing),
                "outbound payload and routing " + label);

            byte[] incoming = Encoding.ASCII.GetBytes("LOCAL REPLY " + label);
            byte[] response = Frame(Data,incoming.Length);
            response[5] = (byte)peer;
            response[6] = (byte)slot;
            BitConverter.GetBytes((ushort)port).CopyTo(response,8);
            BitConverter.GetBytes((ushort)ownPort).CopyTo(response,10);
            incoming.CopyTo(response,HeaderLength);
            server.Send(response,response.Length,client);
            IPEndPoint sender = null;
            byte[] received = caller.Receive(ref sender);
            Check(remote.Equals(sender) && incoming.SequenceEqual(received), "inbound payload and routing " + label);
        }

        static void Test(int slot)
        {
            RequireFreePorts();
            using (var server = Bind(new IPEndPoint(IPAddress.Loopback,0)))
            using (var first = Bind(Endpoint(slot,Ports[0])))
            using (var second = Bind(Endpoint(slot,Ports[1])))
            {
                var handshake = Task.Run(() => Handshake(server,slot));
                int actual;
                IPEndPoint client;
                int roundTrips = 0;
                string address = server.Client.LocalEndPoint.ToString();
                using (var link = Release.Connect(Path.GetFullPath("work/upstream"),address,TestCode,out actual))
                {
                    client = handshake.GetAwaiter().GetResult();
                    Check(actual == slot,"assigned slot");
                    const int all = 63; // six active slots 0 through 5
                    Advertise(server,client,slot,all);
                    Check(link.ConnectedSlots == 6, "six connected relay slots");
                    foreach (int peer in Enumerable.Range(0,6).Where(s => s != slot))
                        foreach (var caller in new[] { first, second })
                            foreach (int port in Ports)
                            {
                                RoundTrip(server,client,caller,slot,peer,port);
                                ++roundTrips;
                            }
                    int rejoin = slot == 0 ? 5 : 0;
                    Advertise(server,client,slot,all & ~(1 << rejoin));
                    Check(link.ConnectedSlots == 5, "disconnected relay peer");
                    Advertise(server,client,slot,all);
                    Check(link.ConnectedSlots == 6, "reconnected relay peer");
                    RoundTrip(server,client,second,slot,rejoin,Ports[0]);
                    Check(roundTrips == 20, "every route tested");
                }
                Check(Receive(server,ref client,ReleaseSlot)[5] == slot, "correct slot released");
                Receive(server,ref client,Bye);
                WaitForRoster(1 << slot);
            }
            RequireFreePorts();
            Console.WriteLine("PASS slot {0}. Five simulated peers, 20 routes plus one round trip after rejoin, clean release.",slot);
        }

        static int Main()
        {
            try
            {
                Test(0);
                Test(5);
                Console.WriteLine("PASS 42 local round trips. One real adapter per trial, no game sessions or Internet traffic.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }
    }
}

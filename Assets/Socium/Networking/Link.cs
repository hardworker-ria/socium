using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Socium
{
    // Bounded, ordered loopback frames. Only the simulation thread processes commands.
    sealed class Link<T> : IDisposable
    {
        const int MaxFrame = 2 * 1024 * 1024;
        readonly TcpClient socket;
        readonly NetworkStream stream;
        readonly ConcurrentQueue<T> input = new ConcurrentQueue<T>();
        readonly BlockingCollection<byte[]> output = new BlockingCollection<byte[]>(64);
        public volatile bool Closed;
        public long Bytes;
        public Link(TcpClient client)
        {
            socket = client;
            socket.NoDelay = true;
            socket.SendTimeout = 3000;
            stream = socket.GetStream();
            new Thread(Read) { IsBackground = true }.Start();
            new Thread(Write) { IsBackground = true }.Start();
        }
        public bool Pop(out T value) => input.TryDequeue(out value);
        public void Send(byte[] packet)
        {
            if (Closed) return;
            try
            {
                if (packet.Length>MaxFrame) { Dispose(); return; }
                if (!output.TryAdd(packet)) Dispose();
            }
            catch (InvalidOperationException) { Dispose(); }
        }
        byte[] Take(int length)
        {
            byte[] bytes = new byte[length];
            int pos = 0;
            while (pos < length)
            {
                int n = stream.Read(bytes,pos,length-pos);
                if (n == 0) throw new EndOfStreamException();
                pos += n;
            }
            return bytes;
        }
        static byte[] Compress(byte[] packet)
        {
            using var buffer = new MemoryStream();
            using (var zip = new DeflateStream(buffer,CompressionLevel.Fastest,true)) zip.Write(packet,0,packet.Length);
            return buffer.ToArray();
        }
        static byte[] Expand(byte[] packet)
        {
            using var source = new MemoryStream(packet);
            using var zip = new DeflateStream(source,CompressionMode.Decompress);
            using var buffer = new MemoryStream();
            byte[] chunk = new byte[4096];
            int n;
            while((n=zip.Read(chunk,0,chunk.Length))>0)
            {
                if (buffer.Length+n>MaxFrame) throw new InvalidDataException("Слишком большой кадр");
                buffer.Write(chunk,0,n);
            }
            return buffer.ToArray();
        }
        void Read()
        {
            try
            {
                while (!Closed)
                {
                    int n = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Take(4),0));
                    if (n <= 0 || n > MaxFrame || input.Count >= 128) break;
                    input.Enqueue(Wire<T>.Decode(Expand(Take(n))));
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is SocketException || e is InvalidOperationException) { }
            finally { Dispose(); }
        }
        void Write()
        {
            try
            {
                foreach (var raw in output.GetConsumingEnumerable())
                {
                    byte[] bytes=Compress(raw);
                    var prefix = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(bytes.Length));
                    stream.Write(prefix,0,4);
                    stream.Write(bytes,0,bytes.Length);
                    Interlocked.Add(ref Bytes, bytes.Length + 4);
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is SocketException || e is InvalidOperationException) { }
            finally { Dispose(); }
        }
        public void Dispose()
        {
            if (Closed) return;
            Closed = true;
            output.CompleteAdding();
            socket.Close();
        }
    }
}

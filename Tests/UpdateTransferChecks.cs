using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Diagnostics;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;
using Nexora.Infrastructure.Update;

internal static class UpdateTransferChecks
{
    internal static async Task Live(string url,long size,string digest,string directory)
    {
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(directory));
        Directory.CreateDirectory(directory);
        using var client=new HttpClient();
        var service=new UpdateService(client,new Logger());
        var elapsed=Stopwatch.StartNew();
        string? path=await service.DownloadAsync(new UpdateManifest { Version="99.0.0",Url=url,Size=size,Sha256=digest },null,default);
        if(path==null || new FileInfo(path).Length!=size || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))!=digest.ToUpperInvariant())
            throw new Exception("Live production downloader failed.");
        Console.WriteLine($"PASS live production downloader {size} bytes, SHA-256 verified, {elapsed.Elapsed.TotalSeconds:F2} seconds");
    }
    internal static async Task Run(Action<bool,string> check)
    {
        byte[] bytes = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray();
        var feed = new UpdateManifest { Version="9.0.0",Url="https://example.invalid/setup.exe",
            Sha256=Convert.ToHexString(SHA256.HashData(bytes)),Size=bytes.Length };
        async Task<(string? Path,Handler Handler)> Test(string mode, CancellationToken token=default,Action? onBody=null)
        {
            var handler=new Handler(bytes,mode,onBody);
            using var client=new HttpClient(handler);
            var service=new UpdateService(client,new Logger()) { DownloadIdleTimeout=TimeSpan.FromMilliseconds(150),
                DownloadHeaderTimeout=TimeSpan.FromMilliseconds(150),DownloadTotalTimeout=TimeSpan.FromSeconds(3) };
            string? path=await service.DownloadAsync(feed,null,token);
            return (path,handler);
        }
        var result=await Test("resume");
        check(result.Path!=null && File.ReadAllBytes(result.Path).SequenceEqual(bytes) && result.Handler.Offsets.SequenceEqual(new long[]{0,100}),
            "A response stalled after its headers times out and resumes from the last byte, then passes the full digest");
        result=await Test("ignore-range");
        check(result.Path!=null && File.ReadAllBytes(result.Path).SequenceEqual(bytes) && result.Handler.Offsets.SequenceEqual(new long[]{0,100}),
            "A server ignoring a resumed Range restarts the file instead of appending duplicate bytes");
        result=await Test("wrong-range");
        check(result.Path==null && result.Handler.Offsets.Count==2,
            "A resumed response with the wrong Content-Range is rejected and cannot reach installation");
        result=await Test("stall");
        check(result.Path==null && result.Handler.Offsets.Count==3,
            "A permanently stalled response stops after three bounded attempts and returns failure");
        result=await Test("headers-stall");
        check(result.Path==null && result.Handler.Offsets.Count==3,
            "A request stalled before headers also stops after bounded attempts");
        result=await Test("truncated");
        check(result.Path!=null && result.Handler.Offsets.SequenceEqual(new long[]{0,100}),
            "An early end of stream resumes and verifies the complete published file");
        using var cancel=new CancellationTokenSource();
        result=await Test("stall",cancel.Token,()=>cancel.Cancel());
        check(result.Path==null && result.Handler.Offsets.Count==1,
            "User cancellation interrupts a stalled body without retrying or installing");
        result=await Test("corrupt");
        check(result.Path==null && result.Handler.Offsets.Count==1,
            "A completed transfer with a wrong digest is never retried as a trusted file");
        foreach (string mode in new[] { "trickle", "stall", "headers-stall" })
        {
            var primary = new Handler(bytes, mode);
            var alternate = new Handler(bytes, "ok");
            using var primaryClient = new HttpClient(primary);
            var service = new UpdateService(primaryClient, new Logger()) {
                DownloadIdleTimeout=TimeSpan.FromMilliseconds(150), DownloadHeaderTimeout=TimeSpan.FromMilliseconds(150),
                DownloadSlowWindow=TimeSpan.FromMilliseconds(100),
                DirectClientFactory=()=>new HttpClient(alternate) };
            string? path = await service.DownloadAsync(feed, null, default);
            check(path != null && File.ReadAllBytes(path).SequenceEqual(bytes) && primary.Offsets.Count == 1 && alternate.Offsets.Count == 1,
                "A " + mode + " proxy route switches once to a verified direct transfer without repeated slow attempts");
        }
        foreach (string mode in new[] { "corrupt", "invalid-range", "stall" })
        {
            int directCalls=0;
            using var canceled=new CancellationTokenSource();
            var primary=new Handler(bytes, mode, mode=="stall" ? ()=>canceled.Cancel() : null);
            using var primaryClient=new HttpClient(primary);
            var service=new UpdateService(primaryClient,new Logger()) { DownloadIdleTimeout=TimeSpan.FromMilliseconds(100),
                DirectClientFactory=()=>{directCalls++;return new HttpClient(new Handler(bytes,"ok"));} };
            string? path=await service.DownloadAsync(feed,null,canceled.Token);
            check(path==null && directCalls==0,"Direct retry never bypasses integrity rejection or user cancellation: "+mode);
        }
    }
    private sealed class Handler(byte[] bytes,string mode,Action? onBody=null) : HttpMessageHandler
    {
        internal readonly List<long> Offsets=new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            long start=request.Headers.Range?.Ranges.Single().From??0;Offsets.Add(start);
            if(mode=="headers-stall")await Task.Delay(Timeout.Infinite,token);
            bool first=Offsets.Count==1, stall=mode=="stall" || first && mode is "resume" or "ignore-range" or "wrong-range";
            bool full=mode=="ignore-range" && !first;
            byte[] payload=full?bytes:bytes[(int)start..];
            if(mode=="corrupt")payload=payload.Select(b=>(byte)(b^255)).ToArray();
            HttpContent content=mode=="trickle" ? new StreamContent(new TrickledStream(payload)) : stall ? new StreamContent(new StalledStream(payload,onBody)) : new ByteArrayContent(mode=="truncated" && first ? payload[..100] : payload);
            content.Headers.ContentLength=payload.Length;
            if(!full)content.Headers.ContentRange=new ContentRangeHeaderValue(mode=="invalid-range" ? 1 : mode=="wrong-range" && !first ? 0:start,bytes.Length-1,bytes.Length);
            return new HttpResponseMessage(full?HttpStatusCode.OK:HttpStatusCode.PartialContent){RequestMessage=request,Content=content};
        }
    }
    private sealed class TrickledStream(byte[] bytes) : Stream
    {
        private int offset;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default)
        {
            await Task.Delay(40,token);
            int n=Math.Min(100,bytes.Length-offset);bytes.AsMemory(offset,n).CopyTo(buffer);offset+=n;return n;
        }
        public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();
        public override void SetLength(long n)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
    private sealed class StalledStream(byte[] bytes,Action? onBody) : Stream
    {
        private bool sent;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default)
        {
            if(!sent){sent=true;int n=Math.Min(100,bytes.Length);bytes.AsMemory(0,n).CopyTo(buffer);onBody?.Invoke();return n;}
            await Task.Delay(Timeout.Infinite,token);return 0;
        }
        public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();
        public override void SetLength(long n)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
    private sealed class Logger:IAppLogger{public void Log(LogLevel level,string text,Exception? exception=null){}}
}

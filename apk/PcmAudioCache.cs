using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace HyperLane.Android;

// Derived audio only; never modifies or deletes source music/ZIPs.
internal sealed class PcmAudioCache(string directory)
{
    private static readonly object Gate=new();
    private const int HeaderBytes=48,MaxSamples=64*1024*1024;
    internal string FileFor(string source,int rate){var f=new FileInfo(source);if(!f.Exists)throw new FileNotFoundException("音源が見つかりません。",source);return Path.Combine(directory,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"pcm-v1\n{f.FullName}\n{f.Length}\n{f.LastWriteTimeUtc.Ticks}\n{rate}")))+".hlpcm");}
    internal short[] GetOrCreate(string source,int rate,Func<short[]> decode,bool requireSaved=false)
    {
        if(rate is <8000 or >384000)throw new ArgumentOutOfRangeException(nameof(rate));
        lock(Gate){
            string path=FileFor(source,rate);
            if(TryRead(path,rate,out var cached))return cached;
            var pcm=decode();if(pcm.Length==0||pcm.Length%2!=0||pcm.Length>MaxSamples)throw new InvalidDataException("音源のPCMサイズが不正です。");
            // Do not publish a conversion if source content changed while it was decoded.
            if(path!=FileFor(source,rate))throw new IOException("準備中に音源が更新されました。もう一度お試しください。");
            try{Write(path,rate,pcm);}catch(IOException)when(!requireSaved){}catch(UnauthorizedAccessException)when(!requireSaved){}
            return pcm;
        }
    }
    private static bool TryRead(string path,int rate,out short[] pcm)
    {
        pcm=[];
        try{
            using var file=File.OpenRead(path);using var reader=new BinaryReader(file);
            if(file.Length<HeaderBytes||reader.ReadUInt64()!=0x3130304D43504C48UL||reader.ReadInt32()!=rate)return false;
            int count=reader.ReadInt32();if(count<=0||count%2!=0||count>MaxSamples||file.Length!=HeaderBytes+count*2L)return false;
            byte[] expected=reader.ReadBytes(32);var samples=new short[count];var bytes=MemoryMarshal.AsBytes(samples.AsSpan());file.ReadExactly(bytes);
            if(!CryptographicOperations.FixedTimeEquals(expected,SHA256.HashData(bytes)))return false;
            pcm=samples;return true;
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    private void Write(string path,int rate,short[] pcm)
    {
        Directory.CreateDirectory(directory);string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using var writer=new BinaryWriter(file,Encoding.UTF8,true);writer.Write(0x3130304D43504C48UL);writer.Write(rate);writer.Write(pcm.Length);var bytes=MemoryMarshal.AsBytes(pcm.AsSpan());writer.Write(SHA256.HashData(bytes));writer.Flush();file.Write(bytes);file.Flush(true);
            }
            File.Move(temporary,path,true);
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}

using System.Security.Cryptography;
using Renci.SshNet;
namespace SecureVault.Infrastructure;
public sealed class SftpStorage(IConfiguration config,ILogger<SftpStorage> log) {
    private readonly SemaphoreSlim slots=new(4,4);
    private SftpClient Connect() {
        var host=config["Sftp:Host"]??throw new InvalidOperationException("Missing SFTP host");
        var port=config.GetValue("Sftp:Port",22);
        var user=config["Sftp:User"]??throw new InvalidOperationException("Missing SFTP user");
        var keyPath=config["Sftp:PrivateKeyPath"]??throw new InvalidOperationException("Missing private key path");
        var pin=(config["Sftp:HostKeySha256"]??"").Trim();
        if(!pin.StartsWith("SHA256:",StringComparison.Ordinal))throw new InvalidOperationException("Expected SHA256 host key fingerprint");
        using var privateKey=new PrivateKeyFile(keyPath);
        // The authentication key is used during Connect; the established session remains usable.
        var client=new SftpClient(host,port,user,privateKey);
        client.ConnectionInfo.Timeout=TimeSpan.FromSeconds(15);
        client.OperationTimeout=TimeSpan.FromSeconds(90);
        client.HostKeyReceived+=(_,e)=>{
            var actual="SHA256:"+Convert.ToBase64String(SHA256.HashData(e.HostKey)).TrimEnd('=');
            e.CanTrust=string.Equals(actual,pin,StringComparison.Ordinal);
        };
        try {client.Connect();return client;} catch {client.Dispose();throw;}
    }
    private static void Validate(string path) {
        // Only /files/<GUID-N>.bin is accepted; no user-supplied remote path.
        if(!path.StartsWith("/files/",StringComparison.Ordinal)||!path.EndsWith(".bin",StringComparison.Ordinal)||!Guid.TryParseExact(path[7..^4],"N",out _))throw new InvalidOperationException("Invalid storage key");
    }
    private async Task Transfer(Action<SftpClient> action,CancellationToken ct) {
        await slots.WaitAsync(ct);
        try { using var c=Connect(); action(c); } finally { slots.Release(); }
    }
    public Task Upload(string path,Stream source,CancellationToken ct) {
        Validate(path);
        return Transfer(c=>{
            var tmp=path+".part";
            try {c.UploadFile(source,tmp,false);c.RenameFile(tmp,path);}
            catch {try{if(c.Exists(tmp))c.DeleteFile(tmp);}catch(Exception e){log.LogWarning(e,"Staging cleanup failed");}throw;}
        },ct);
    }
    public Task Download(string path,Stream destination,long expectedBytes,CancellationToken ct) {Validate(path);return Transfer(c=>{if(c.GetAttributes(path).Size!=expectedBytes)throw new IOException("Remote size mismatch");using var input=c.OpenRead(path);var buffer=new byte[65536];long count=0;int read;while((read=input.Read(buffer,0,buffer.Length))>0){ct.ThrowIfCancellationRequested();count+=read;if(count>expectedBytes)throw new IOException("Remote file exceeded expected size");destination.Write(buffer,0,read);}},ct);}
    public Task Delete(string path,CancellationToken ct) {Validate(path);return Transfer(c=>{if(c.Exists(path))c.DeleteFile(path);},ct);}
}

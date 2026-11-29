using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
using SecureVault.Infrastructure;
namespace SecureVault.Features;
public static class Files {
    public const long MaxBytes=50L*1024*1024;
    private static readonly HashSet<string> Extensions=new(StringComparer.OrdinalIgnoreCase){".pdf",".docx",".xlsx",".pptx",".txt",".csv",".png",".jpg",".jpeg"};
    private static bool ValidFileName(string? n)=>n is {Length:>0 and <=220}&&n==n.Trim()&&!n.Any(char.IsControl)&&n.IndexOfAny(['/', '\\', ':', '*','?','"','<','>','|'])<0&&n!="."&&n!=".."&&Extensions.Contains(Path.GetExtension(n));
    private static FileStream TempFile(){var o=new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.ReadWrite,Share=FileShare.None,Options=FileOptions.DeleteOnClose|FileOptions.Asynchronous};if(OperatingSystem.IsLinux()||OperatingSystem.IsMacOS())o.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;return new FileStream(Path.Combine(Path.GetTempPath(),"vault-"+Guid.NewGuid().ToString("N")),o);}
    public static void MapFiles(this WebApplication app) {
        var g=app.MapGroup("/api/files").RequireAuthorization("FileAccess");
        g.MapGet("",async (HttpContext c,VaultDb db)=>Results.Ok(await db.VisibleFiles(c).Where(x=>x.State==FileStates.Ready).OrderByDescending(x=>x.UpdatedAt).Take(1000).Select(x=>new{x.Id,x.Name,x.SizeBytes,x.UpdatedAt,x.OwnerId,OwnerName=x.Owner.DisplayName}).ToListAsync()));
        g.MapPost("",async (HttpContext c,VaultDb db,SftpStorage storage,ILoggerFactory logger)=>{
            if(!c.Request.HasFormContentType)return Common.Error("Yêu cầu multipart/form-data.");
            IFormCollection form;
            try{form=await c.Request.ReadFormAsync(c.RequestAborted);}catch(InvalidDataException){return Common.Error("Dữ liệu multipart không hợp lệ hoặc vượt giới hạn.",400);}catch(BadHttpRequestException){return Common.Error("Yêu cầu tải lên không hợp lệ.",400);}
            var part=form.Files.GetFile("file");
            if(part is null||form.Files.Count!=1||part.Length<=0||part.Length>MaxBytes||!ValidFileName(part.FileName)) {db.Audit(c,"UPLOAD",part?.FileName??"File",false,detail:"VALIDATION");await db.SaveChangesAsync();return Common.Error("Tệp không hợp lệ. Tối đa 50 MiB; chỉ PDF, Office mới, TXT, CSV, PNG, JPG.");}
            using var source=part.OpenReadStream();
            var digest=Convert.ToHexString(await SHA256.HashDataAsync(source,c.RequestAborted));source.Position=0;
            var f=new StoredFile{OwnerId=c.UserId(),Name=part.FileName,SizeBytes=part.Length,Sha256=digest};f.RemotePath="/files/"+f.Id.ToString("N")+".bin";
            db.Files.Add(f);await db.SaveChangesAsync();
            try {await storage.Upload(f.RemotePath,source,c.RequestAborted);}
            catch(Exception ex){logger.CreateLogger("Files").LogError(ex,"Upload failed for {Id}",f.Id);f.State=FileStates.Failed;f.UpdatedAt=DateTimeOffset.UtcNow;db.Audit(c,"UPLOAD",f.Name,false,f.Id,"SFTP_ERROR");await db.SaveChangesAsync(CancellationToken.None);return Common.Error("Không thể truyền tệp đến máy chủ SFTP.",503);}
            f.State=FileStates.Ready;f.UpdatedAt=DateTimeOffset.UtcNow;db.Audit(c,"UPLOAD",f.Name,true,f.Id);await db.SaveChangesAsync(CancellationToken.None);
            return Results.Created("/api/files/"+f.Id,new{f.Id,f.Name,f.SizeBytes,f.UpdatedAt});
        });
        g.MapGet("/{id:guid}/download",async (Guid id,HttpContext c,VaultDb db,SftpStorage storage,ILoggerFactory logger)=>{
            var f=await db.VisibleFiles(c).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.State==FileStates.Ready);
            if(f is null){db.Audit(c,"DOWNLOAD",id.ToString(),false,detail:"NOT_FOUND_OR_DENIED");await db.SaveChangesAsync();return Results.NotFound();}
            var tmp=TempFile();
            try {await storage.Download(f.RemotePath,tmp,f.SizeBytes,c.RequestAborted);if(tmp.Length!=f.SizeBytes)throw new IOException("Length mismatch");tmp.Position=0;var digest=Convert.ToHexString(await SHA256.HashDataAsync(tmp,c.RequestAborted));if(digest!=f.Sha256)throw new IOException("Digest mismatch");tmp.Position=0;}
            catch(Exception ex){await tmp.DisposeAsync();logger.CreateLogger("Files").LogError(ex,"Download failed for {Id}",id);db.Audit(c,"DOWNLOAD",f.Name,false,f.Id,"SFTP_OR_INTEGRITY_ERROR");await db.SaveChangesAsync(CancellationToken.None);return Common.Error("Không thể tải tệp hoặc kiểm tra toàn vẹn thất bại.",503);}
            // A successful event means SFTP retrieval and digest verification, not browser receipt.
            try{db.Audit(c,"DOWNLOAD",f.Name,true,f.Id,"RESPONSE_PREPARED");await db.SaveChangesAsync(CancellationToken.None);return Results.File(tmp,"application/octet-stream",f.Name,enableRangeProcessing:false);}catch{await tmp.DisposeAsync();throw;}
        });
        g.MapPatch("/{id:guid}",async (Guid id,RenameRequest r,HttpContext c,VaultDb db)=>{
            var f=await db.VisibleFiles(c).SingleOrDefaultAsync(x=>x.Id==id&&x.State==FileStates.Ready);
            if(f is null)return Results.NotFound();
            if(!ValidFileName(r.Name)||!string.Equals(Path.GetExtension(r.Name),Path.GetExtension(f.Name),StringComparison.OrdinalIgnoreCase))return Common.Error("Tên không hợp lệ hoặc thay đổi phần mở rộng tệp.");
            var previous=f.Name;f.Name=r.Name!;f.UpdatedAt=DateTimeOffset.UtcNow;db.Audit(c,"RENAME",previous+" → "+f.Name,true,f.Id);
            try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){return Common.Error("Tệp vừa được cập nhật, vui lòng làm mới.",409);}return Results.Ok(new{f.Id,f.Name});
        });
        g.MapDelete("/{id:guid}",async (Guid id,HttpContext c,VaultDb db,SftpStorage storage,ILoggerFactory logger)=>{
            var q=db.VisibleFiles(c).Where(x=>x.Id==id&&x.State==FileStates.Ready);
            var changed=await q.ExecuteUpdateAsync(s=>s.SetProperty(f=>f.State,FileStates.Deleting).SetProperty(f=>f.UpdatedAt,DateTimeOffset.UtcNow));if(changed==0)return Results.NotFound();
            var f=await db.Files.SingleAsync(x=>x.Id==id);
            try{await storage.Delete(f.RemotePath,c.RequestAborted);}
            catch(Exception ex){logger.CreateLogger("Files").LogError(ex,"Delete failed for {Id}",id);f.State=FileStates.DeleteFailed;f.UpdatedAt=DateTimeOffset.UtcNow;db.Audit(c,"DELETE",f.Name,false,f.Id,"SFTP_ERROR");await db.SaveChangesAsync(CancellationToken.None);return Common.Error("Không thể xác nhận việc xóa trên SFTP. Liên hệ IT để đối soát.",503);}
            f.State=FileStates.Deleted;f.UpdatedAt=DateTimeOffset.UtcNow;db.Audit(c,"DELETE",f.Name,true,f.Id);await db.SaveChangesAsync(CancellationToken.None);return Results.NoContent();
        });
    }
}

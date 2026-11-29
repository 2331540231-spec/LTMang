using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
using SecureVault.Infrastructure;
namespace SecureVault.Features;
public static class Administration {
    public static void MapAdministration(this WebApplication app) {
        var users=app.MapGroup("/api/users").RequireAuthorization("AdminOnly");
        users.MapGet("",async (VaultDb db)=>Results.Ok(await db.Users.OrderBy(u=>u.DisplayName).Take(1000).Select(u=>new{u.Id,u.Email,u.DisplayName,u.Role,u.Active,u.MustChangePassword}).ToListAsync()));
        users.MapPost("",async (CreateUserRequest r,HttpContext c,VaultDb db,IPasswordHasher<AppUser> hasher)=>{
            if(!Common.ValidEmail(r.Email)||!Common.ValidName(r.DisplayName)||!Roles.Valid(r.Role)||!Common.ValidPassword(r.Password))return Common.Error("Thông tin người dùng hoặc mật khẩu không hợp lệ.");
            var normalized=r.Email!.ToUpperInvariant();if(await db.Users.AnyAsync(x=>x.NormalizedEmail==normalized))return Common.Error("Email đã tồn tại.",409);
            var u=new AppUser{Email=r.Email!,NormalizedEmail=normalized,DisplayName=r.DisplayName!.Trim(),Role=r.Role!};u.PasswordHash=hasher.HashPassword(u,r.Password!);db.Users.Add(u);db.Audit(c,"CREATE_USER",u.Email,true);
            try{await db.SaveChangesAsync();}catch(DbUpdateException){return Common.Error("Không thể tạo người dùng hoặc email đã tồn tại.",409);}return Results.Created("/api/users/"+u.Id,Common.UserDto(u));
        });
        users.MapPatch("/{id:guid}",async (Guid id,UpdateUserRequest r,HttpContext c,VaultDb db)=>{
            if(!Roles.Valid(r.Role)||id==c.UserId())return Common.Error("Không thể thay đổi vai trò hoặc trạng thái của chính mình.");
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            // Recheck the acting administrator inside the transaction to prevent mutual demotion races.
            if(!await db.Users.AnyAsync(x=>x.Id==c.UserId()&&x.Active&&x.Role==Roles.Admin&&!x.MustChangePassword))return Results.Forbid();
            var u=await db.Users.SingleOrDefaultAsync(x=>x.Id==id);if(u is null)return Results.NotFound();
            u.Role=r.Role!;u.Active=r.Active;u.SecurityStamp=Guid.NewGuid();db.Audit(c,"UPDATE_USER",u.Email,true);await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(Common.UserDto(u));
        });
        app.MapGet("/api/history",async (HttpContext c,VaultDb db)=>Results.Ok(await db.VisibleHistory(c).OrderByDescending(x=>x.Id).Take(200).Select(x=>new{x.Id,x.ActorName,x.Action,x.Target,x.Success,x.Detail,x.CreatedAt}).ToListAsync())).RequireAuthorization("ReadyUser");
        app.MapGet("/api/dashboard",async (HttpContext c,VaultDb db)=>{
            var canRead=!c.User.IsInRole(Roles.Auditor);var files=db.VisibleFiles(c).Where(x=>x.State==FileStates.Ready);var cutoff=DateTimeOffset.UtcNow.AddDays(-7);
            return Results.Ok(new{FileCount=canRead?await files.CountAsync():0,TotalBytes=canRead?(await files.SumAsync(x=>(long?)x.SizeBytes)??0):0,Transfers7d=await db.VisibleHistory(c).CountAsync(x=>x.Success&&x.CreatedAt>=cutoff&&(x.Action=="UPLOAD"||x.Action=="DOWNLOAD")),ActiveUsers=c.IsAdmin()?await db.Users.CountAsync(x=>x.Active):0});
        }).RequireAuthorization("ReadyUser");
    }
}

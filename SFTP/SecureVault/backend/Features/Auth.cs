using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
using SecureVault.Infrastructure;
namespace SecureVault.Features;
public sealed class DummyPassword(IPasswordHasher<AppUser> hasher) {
    public AppUser User {get;}=new();
    public string Hash {get;}=hasher.HashPassword(new AppUser(),Guid.NewGuid().ToString());
}
public static class Auth {
    public static void MapAuth(this WebApplication app) {
        var g=app.MapGroup("/api/auth");
        g.MapGet("/csrf",(HttpContext c,IAntiforgery anti)=>Results.Ok(new{token=anti.GetAndStoreTokens(c).RequestToken}));
        g.MapPost("/login",async (LoginRequest r,HttpContext c,VaultDb db,IPasswordHasher<AppUser> hasher,DummyPassword dummy)=>{
            if(!Common.ValidEmail(r.Email)||r.Password is not {Length:>0 and <=128})return Common.Error("Email hoặc mật khẩu không hợp lệ.",401);
            var u=await db.Users.SingleOrDefaultAsync(x=>x.NormalizedEmail==r.Email!.ToUpperInvariant());
            var result=hasher.VerifyHashedPassword(u??dummy.User,u?.PasswordHash??dummy.Hash,r.Password!);
            if(u is null||!u.Active||result==PasswordVerificationResult.Failed){db.Audit(c,"LOGIN",r.Email!,false,detail:"INVALID_CREDENTIALS",actor:u);await db.SaveChangesAsync();return Common.Error("Email hoặc mật khẩu không hợp lệ.",401);}
            if(result==PasswordVerificationResult.SuccessRehashNeeded)u.PasswordHash=hasher.HashPassword(u,r.Password!);
            db.Audit(c,"LOGIN",u.Email,true,actor:u);await db.SaveChangesAsync();await Common.SignIn(c,u);return Results.Ok(Common.UserDto(u));
        }).RequireRateLimiting("login");
        g.MapGet("/me",async (HttpContext c,VaultDb db)=>Results.Ok(Common.UserDto(await db.Users.SingleAsync(u=>u.Id==c.UserId())))).RequireAuthorization();
        g.MapPost("/logout",async (HttpContext c,VaultDb db)=>{var u=await db.Users.SingleAsync(x=>x.Id==c.UserId());u.SecurityStamp=Guid.NewGuid();db.Audit(c,"LOGOUT","Session",true);await db.SaveChangesAsync();await c.SignOutAsync();return Results.NoContent();}).RequireAuthorization();
        g.MapPost("/password",async (PasswordRequest r,HttpContext c,VaultDb db,IPasswordHasher<AppUser> hasher)=>{
            var u=await db.Users.SingleAsync(x=>x.Id==c.UserId());
            if(!Common.ValidPassword(r.NewPassword)||r.NewPassword==r.CurrentPassword)return Common.Error("Mật khẩu mới cần ít nhất 12 ký tự, có chữ và số, khác mật khẩu hiện tại.");
            if(r.CurrentPassword is not {Length:>0 and <=128}||hasher.VerifyHashedPassword(u,u.PasswordHash,r.CurrentPassword)==PasswordVerificationResult.Failed){db.Audit(c,"CHANGE_PASSWORD","Account",false);await db.SaveChangesAsync();return Common.Error("Mật khẩu hiện tại không đúng.");}
            u.PasswordHash=hasher.HashPassword(u,r.NewPassword!);u.SecurityStamp=Guid.NewGuid();u.MustChangePassword=false;
            db.Audit(c,"CHANGE_PASSWORD","Account",true);await db.SaveChangesAsync();await Common.SignIn(c,u);return Results.Ok(Common.UserDto(u));
        }).RequireAuthorization().RequireRateLimiting("login");
    }
}

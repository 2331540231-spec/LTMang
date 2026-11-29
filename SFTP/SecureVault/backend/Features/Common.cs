using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
using SecureVault.Infrastructure;
namespace SecureVault.Features;
public static class Common {
    public static Guid UserId(this HttpContext c)=>Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public static bool IsAdmin(this HttpContext c)=>c.User.IsInRole(Roles.Admin);
    public static object UserDto(AppUser u)=>new{u.Id,u.Email,u.DisplayName,u.Role,u.Active,u.MustChangePassword};
    public static IQueryable<StoredFile> VisibleFiles(this VaultDb db,HttpContext c){var q=db.Files.AsQueryable();return c.IsAdmin()?q:q.Where(f=>f.OwnerId==c.UserId());}
    public static IQueryable<AuditEvent> VisibleHistory(this VaultDb db,HttpContext c)=>c.IsAdmin()||c.User.IsInRole(Roles.Auditor)?db.AuditEvents:db.AuditEvents.Where(x=>x.ActorId==c.UserId());
    public static void Audit(this VaultDb db,HttpContext c,string action,string target,bool success,Guid? fileId=null,string? detail=null,AppUser? actor=null) {
        db.AuditEvents.Add(new AuditEvent{ActorId=actor?.Id??(c.User.Identity?.IsAuthenticated==true?c.UserId():null),ActorName=actor?.DisplayName??c.User.Identity?.Name??"Anonymous",Action=action,Target=target.Length>254?target[..254]:target,Success=success,FileId=fileId,Detail=detail,Ip=c.Connection.RemoteIpAddress?.ToString()});
    }
    public static Task SignIn(HttpContext c,AppUser u) {
        var claims=new[]{new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.DisplayName),new Claim(ClaimTypes.Role,u.Role),new Claim("stamp",u.SecurityStamp.ToString()),new Claim("password_pending",u.MustChangePassword?"1":"0")};
        return c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(new ClaimsIdentity(claims,CookieAuthenticationDefaults.AuthenticationScheme)),new AuthenticationProperties{IsPersistent=false});
    }
    public static bool ValidPassword(string? p)=>p is {Length:>=12 and <=128}&&p.Any(char.IsLetter)&&p.Any(char.IsDigit);
    public static bool ValidEmail(string? e)=>e is {Length:>0 and <=254}&&MailAddress.TryCreate(e,out var m)&&m.Address.Equals(e,StringComparison.OrdinalIgnoreCase);
    public static bool ValidName(string? n)=>n is {Length:>0 and <=120}&&!n.Any(char.IsControl)&&!string.IsNullOrWhiteSpace(n);
    public static IResult Error(string message,int status=400)=>Results.Json(new{error=message},statusCode:status);
    public static async Task Bootstrap(WebApplication app) {
        using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<VaultDb>();
        // Pilot only: production must use reviewed migrations and separate migration credentials.
        if(app.Configuration.GetValue<bool>("Bootstrap:CreateSchema"))await db.Database.EnsureCreatedAsync();
        if(await db.Users.AnyAsync())return;
        var email=app.Configuration["Bootstrap:AdminEmail"];var password=app.Configuration["Bootstrap:AdminPassword"];
        if(!ValidEmail(email)||!ValidPassword(password))throw new InvalidOperationException("Configure a strong initial administrator password and email.");
        var admin=new AppUser{Email=email!,NormalizedEmail=email!.ToUpperInvariant(),DisplayName="Quản trị hệ thống",Role=Roles.Admin};
        admin.PasswordHash=scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>().HashPassword(admin,password!);
        db.Users.Add(admin);await db.SaveChangesAsync();
    }
}

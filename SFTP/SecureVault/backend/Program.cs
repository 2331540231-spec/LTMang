using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
using SecureVault.Features;
using SecureVault.Infrastructure;
var b=WebApplication.CreateBuilder(args);
var local=b.Environment.IsEnvironment("LocalDemo");
var cookiePolicy=local?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
b.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=52L*1024*1024);
b.Services.Configure<FormOptions>(o=>o.MultipartBodyLengthLimit=Files.MaxBytes+1024*1024);
b.Services.AddDbContext<VaultDb>(o=>o.UseSqlServer(b.Configuration.GetConnectionString("Vault")??throw new InvalidOperationException("Missing database connection")));
b.Services.AddSingleton<SftpStorage>();
b.Services.AddSingleton<IPasswordHasher<AppUser>,PasswordHasher<AppUser>>();
b.Services.Configure<PasswordHasherOptions>(o=>o.IterationCount=210000);
b.Services.AddSingleton<DummyPassword>();
var dp=b.Services.AddDataProtection().SetApplicationName("SecureVault");
var keys=b.Configuration["DataProtection:KeyDirectory"];if(!string.IsNullOrEmpty(keys))dp.PersistKeysToFileSystem(new DirectoryInfo(keys));
b.Services.AddAntiforgery(o=>{o.HeaderName="X-CSRF-TOKEN";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=cookiePolicy;});
b.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=>{
    o.Cookie.Name="SecureVault.Session";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=cookiePolicy;o.ExpireTimeSpan=TimeSpan.FromHours(8);o.SlidingExpiration=false;
    o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
    o.Events.OnRedirectToAccessDenied=c=>{c.Response.StatusCode=403;return Task.CompletedTask;};
    o.Events.OnValidatePrincipal=async c=>{
        var id=c.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);var stamp=c.Principal?.FindFirstValue("stamp");
        var db=c.HttpContext.RequestServices.GetRequiredService<VaultDb>();
        if(!Guid.TryParse(id,out var uid)||!Guid.TryParse(stamp,out var securityStamp)||!await db.Users.AnyAsync(u=>u.Id==uid&&u.Active&&u.SecurityStamp==securityStamp)) {c.RejectPrincipal();await c.HttpContext.SignOutAsync();}
    };
});
b.Services.AddAuthorization(o=>{
    o.AddPolicy("ReadyUser",p=>p.RequireAuthenticatedUser().RequireClaim("password_pending","0"));
    o.AddPolicy("FileAccess",p=>p.RequireAuthenticatedUser().RequireClaim("password_pending","0").RequireRole(Roles.Admin,Roles.Member));
    o.AddPolicy("AdminOnly",p=>p.RequireAuthenticatedUser().RequireClaim("password_pending","0").RequireRole(Roles.Admin));
});
b.Services.AddRateLimiter(o=>{
    o.RejectionStatusCode=429;
    o.AddPolicy("login",c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
    o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=240,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
});
b.Services.AddProblemDetails();
var app=b.Build();
app.UseExceptionHandler();
app.Use(async (c,next)=>{
    c.Response.Headers["X-Content-Type-Options"]="nosniff";c.Response.Headers["X-Frame-Options"]="DENY";c.Response.Headers["Referrer-Policy"]="no-referrer";
    c.Response.Headers["Content-Security-Policy"]="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'";
    if(c.Request.Path.StartsWithSegments("/api"))c.Response.Headers.CacheControl="no-store";
    await next(c);
});
app.UseDefaultFiles();app.UseStaticFiles();app.UseRouting();app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();app.UseAntiforgery();
// Explicit antiforgery validation also covers JSON POST/PATCH and DELETE.
app.Use(async (c,next)=>{
    if(c.Request.Path.StartsWithSegments("/api")&&!HttpMethods.IsGet(c.Request.Method)&&!HttpMethods.IsHead(c.Request.Method)&&!HttpMethods.IsOptions(c.Request.Method)){
        try{if(!c.Request.Headers.ContainsKey("X-CSRF-TOKEN")){c.Response.StatusCode=400;await c.Response.WriteAsJsonAsync(new{error="Thiếu CSRF token."});return;}await c.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(c);}
        catch(AntiforgeryValidationException){c.Response.StatusCode=400;await c.Response.WriteAsJsonAsync(new{error="CSRF token không hợp lệ. Làm mới trang và thử lại."});return;}
    }
    await next(c);
});
app.MapAuth();app.MapFiles();app.MapAdministration();
app.MapGet("/api/health",async(VaultDb db)=>await db.Database.CanConnectAsync()?Results.Ok(new{database="reachable"}):Results.StatusCode(503));
app.MapFallback("/api/{**path}",()=>Results.NotFound());
app.MapFallbackToFile("index.html");
await Common.Bootstrap(app);
app.Run();

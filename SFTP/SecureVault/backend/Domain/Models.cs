using System.ComponentModel.DataAnnotations;
namespace SecureVault.Domain;
public static class Roles { public const string Admin="Admin", Member="Member", Auditor="Auditor"; public static bool Valid(string? s)=>s is Admin or Member or Auditor; }
public sealed class AppUser {
    public Guid Id {get;set;}=Guid.NewGuid();
    [MaxLength(254)] public string Email {get;set;}="";
    [MaxLength(254)] public string NormalizedEmail {get;set;}="";
    [MaxLength(120)] public string DisplayName {get;set;}="";
    [MaxLength(512)] public string PasswordHash {get;set;}="";
    [MaxLength(16)] public string Role {get;set;}=Roles.Member;
    public bool Active {get;set;}=true;
    public bool MustChangePassword {get;set;}=true;
    public Guid SecurityStamp {get;set;}=Guid.NewGuid();
    public DateTimeOffset CreatedAt {get;set;}=DateTimeOffset.UtcNow;
    [Timestamp] public byte[] Version {get;set;}=[];
}
public static class FileStates { public const string Pending="Pending", Ready="Ready", Failed="Failed", Deleting="Deleting", DeleteFailed="DeleteFailed", Deleted="Deleted"; }
public sealed class StoredFile {
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid OwnerId {get;set;}
    public AppUser Owner {get;set;}=null!;
    [MaxLength(220)] public string Name {get;set;}="";
    [MaxLength(100)] public string RemotePath {get;set;}="";
    [MaxLength(64)] public string Sha256 {get;set;}="";
    public long SizeBytes {get;set;}
    [MaxLength(20)] public string State {get;set;}=FileStates.Pending;
    public DateTimeOffset CreatedAt {get;set;}=DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt {get;set;}=DateTimeOffset.UtcNow;
    [Timestamp] public byte[] Version {get;set;}=[];
}
public sealed class AuditEvent {
    public long Id {get;set;}
    public Guid? ActorId {get;set;}
    public AppUser? Actor {get;set;}
    public Guid? FileId {get;set;}
    public StoredFile? File {get;set;}
    [MaxLength(254)] public string ActorName {get;set;}="";
    [MaxLength(32)] public string Action {get;set;}="";
    [MaxLength(254)] public string Target {get;set;}="";
    public bool Success {get;set;}
    [MaxLength(100)] public string? Detail {get;set;}
    [MaxLength(64)] public string? Ip {get;set;}
    public DateTimeOffset CreatedAt {get;set;}=DateTimeOffset.UtcNow;
}
public record LoginRequest(string? Email,string? Password);
public record PasswordRequest(string? CurrentPassword,string? NewPassword);
public record CreateUserRequest(string? Email,string? DisplayName,string? Role,string? Password);
public record UpdateUserRequest(string? Role,bool Active);
public record RenameRequest(string? Name);

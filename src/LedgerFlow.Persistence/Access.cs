using LedgerFlow.Application;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    const string Roles = "select r.* from AspNetRoles r join AspNetUserRoles ur on r.Id=ur.RoleId where ur.UserId=@user";
    const string Rights = "select distinct p.* from Permissions p join RolePermissions rp on rp.PermissionId=p.Id join AspNetUserRoles ur on ur.RoleId=rp.RoleId where ur.UserId=@actor";
    void Authorize()
    {
        Auth(Scalar<int>("select count(*) from Sessions s join AspNetUsers u on s.UserId=u.Id where u.Active=1 and s.UserId=@actor and s.Id=@Session and s.SecurityVersion=u.SecurityVersion and u.SecurityVersion=@Version and s.RevokedAt is null and s.ExpiresAt>@now", new
        {
            actor,
            req.Session,
            req.Version,
            now
        }) == 1);
        family = Scalar<string>("select r.Family from AspNetRoles r join AspNetUserRoles ur on ur.RoleId=r.Id where ur.UserId=@actor", new
        {
            actor
        });
        if (family == "SuperAdmin")
            Allowed(req.Sandbox && Scalar<int>("select count(*) from AspNetUsers u join AspNetUserRoles ur on ur.UserId=u.Id join AspNetRoles r on r.Id=ur.RoleId where u.Id=@actor and u.TwoFactorEnabled=1 and r.IsSystem=1 and r.NormalizedName='SUPERADMIN'",new {actor})==1);
        Allowed(Rows(Rights + " and p.Code=@op", new
        {
            actor,
            op
        }).Count == 1 && Scope(op));
    }
    bool Unified => family == "SuperAdmin" && req.Sandbox;
    bool Scope(string name) => Unified || name is "GetMe" or "MyPermissions" or "ListSessions" or "RevokeSession" || LedgerFlow.Contracts.Operation.All[name].Family == family || family == "Simulator" && req.Sandbox && name is "ListDeposits" or "ListWithdrawals" || family == "Finance" && name == "DifferenceReport";
    Member User(Guid user) => db.Users.SingleOrDefault(x => x.Id == user) ?? throw new Fault(404, "NOT_FOUND");
    object UserView(Guid user)
    {
        var u = User(user);
        tag = Tag(u.RowVersion);
        return new
        {
            u.Id,
            u.CreatedAt,
            u.Email,
            status = u.Active ? "Active" : "Disabled",
            roles = Rows(Roles, new
            {
                user
            }).Select(x => (string)x.Name),
            mfaEnabled = u.TwoFactorEnabled,
            beneficiaries = user == actor ? Rows("select Id beneficiaryId,Currency,Label from DemoBeneficiaries where UserId=@user and Enabled=1", new
            {
                user
            }) : null
        };
    }
    object RoleView(Guid role)
    {
        var r = One("select * from AspNetRoles where Id=@role", new
        {
            role
        });
        tag = Tag((byte[])r.RowVersion);
        return new
        {
            r.Id,
            r.CreatedAt,
            r.Name,
            r.Family,
            r.IsSystem,
            permissionIds = Rows("select PermissionId from RolePermissions where RoleId=@role", new
            {
                role
            }).Select(x => x.PermissionId)
        };
    }
    void Revoke(Guid user) => Exec("update AspNetUsers set SecurityVersion=SecurityVersion+1 where Id=@user;update Sessions set RevokedAt=@now where UserId=@user and RevokedAt is null;update MfaChallenges set UsedAt=@now where UserId=@user and UsedAt is null", new { user, now });
    Response Reject()
    {
        Audit("UNAUTHENTICATED");
        db.Database.CurrentTransaction!.Commit();
        throw new Rejected();
    }
    class Rejected : Exception;
    Response Issue(Member u, Guid? existing = null, Guid? previous = null)
    {
        actor = u.Id;
        var sid = existing ?? Guid.NewGuid();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));
        var tid = Guid.NewGuid();
        if (existing == null)
            Exec("insert Sessions(Id,CreatedAt,UserId,ExpiresAt,SecurityVersion) values(@sid,@now,@actor,dateadd(day,7,@now),@SecurityVersion)", new
            {
                sid,
                now,
                actor,
                u.SecurityVersion
            });
        Exec("insert RefreshTokens(Id,CreatedAt,SessionId,TokenHash,ExpiresAt) values(@tid,@now,@sid,@hash,dateadd(day,7,@now))", new
        {
            tid,
            now,
            sid,
            hash = Request.Hash(token)
        });
        if (previous != null)
            Exec("update RefreshTokens set UsedAt=@now,ReplacedById=@tid where Id=@previous", new
            {
                now,
                tid,
                previous
            });
        return Result(new
        {
            accessToken = security.Sign(actor, sid, u.SecurityVersion, now),
            expiresAt = now.AddMinutes(10)
        }, refresh: token);
    }
    Response Access()
    {
        var password = S("password");
        var hasher = new PasswordHasher<Member>();
        var email = S("email").Trim();
        var normalized = email.ToUpperInvariant();
        switch (op)
        {
            case "Register":
                {
                    Valid(password.Length >= 12 && email.Length <= 256 && System.Net.Mail.MailAddress.TryCreate(email, out var address) && address.Address == email);
                    Check(!db.Users.Any(x => x.NormalizedEmail == normalized));
                    var u = new Member { Id = Guid.NewGuid(), Email = email, UserName = email, NormalizedUserName = normalized, NormalizedEmail = normalized, CreatedAt = now, SecurityStamp = Guid.NewGuid().ToString(), LockoutEnabled = true };
                    u.PasswordHash = hasher.HashPassword(u, password);
                    db.Add(u);
                    db.SaveChanges();
                    actor = u.Id;
                    resource = actor;
                    Exec("insert AspNetUserRoles(UserId,RoleId) select @actor,Id from AspNetRoles where Name='Customer';insert DemoBeneficiaries(UserId,Currency,Label) select @actor,Code,concat('Demo ',Code) from Currencies", new
                    {
                        actor
                    });
                    return Result(UserView(actor), "/api/v1/users/me");
                }
            case "Login":
                {
                    var u = db.Users.SingleOrDefault(x => x.NormalizedEmail == normalized);
                    if (u == null || !u.Active || u.LockoutEnd > now)
                        throw new Fault(401, "UNAUTHENTICATED");
                    actor = u.Id;
                    if (hasher.VerifyHashedPassword(u, u.PasswordHash!, password) == PasswordVerificationResult.Failed)
                    {
                        if (++u.AccessFailedCount >= 5)
                        {
                            u.LockoutEnd = now.AddMinutes(15);
                            u.AccessFailedCount = 0;
                        }
                        db.SaveChanges();
                        return Reject();
                    }
                    u.AccessFailedCount = 0;
                    db.SaveChanges();
                    var roles = Rows(Roles, new
                    {
                        user = actor
                    });
                    Auth(roles.Count == 1 && (roles[0].Family == "Customer" || u.TwoFactorEnabled));
                    Allowed(roles[0].Family != "SuperAdmin" || req.Sandbox);
                    if (!u.TwoFactorEnabled)
                        return Issue(u);
                    var challengeId = Guid.NewGuid();
                    var expiresAt = now.AddMinutes(3);
                    Exec("insert MfaChallenges(Id,CreatedAt,UserId,ExpiresAt,Purpose,SecurityVersion) values(@challengeId,@now,@actor,@expiresAt,'Login',@SecurityVersion)", new
                    {
                        challengeId,
                        now,
                        actor,
                        expiresAt,
                        u.SecurityVersion
                    });
                    return Result(new
                    {
                        challengeId,
                        expiresAt,
                        mfaRequired = true
                    });
                }
            case "VerifyLogin":
                {
                    var challenge = G("challengeId");
                    var c = Rows("select c.* from MfaChallenges c join AspNetUsers u on c.UserId=u.Id and u.Active=1 and u.SecurityVersion=c.SecurityVersion where c.Id=@challenge and c.ExpiresAt>@now and c.UsedAt is null and c.Attempts<5", new
                    {
                        challenge,
                        now
                    }).SingleOrDefault();
                    if (c == null)
                        throw new Fault(401, "UNAUTHENTICATED");
                    actor = c.UserId;
                    var u = User(actor);
                    if (!security.Verify(u.ProtectedKey!, S("code"), now))
                    {
                        Exec("update MfaChallenges set Attempts=Attempts+1 where Id=@challenge", new
                        {
                            challenge
                        });
                        return Reject();
                    }
                    Exec("update MfaChallenges set UsedAt=@now where Id=@challenge", new
                    {
                        challenge,
                        now
                    });
                    return Issue(u);
                }
            case "Logout":
            case "Refresh":
                {
                    var row = Rows("select t.Id,t.SessionId,t.UsedAt,s.UserId from RefreshTokens t join Sessions s on t.SessionId=s.Id join AspNetUsers u on u.Id=s.UserId where t.TokenHash=@hash and t.ExpiresAt>@now and s.ExpiresAt>@now and s.RevokedAt is null and u.Active=1 and s.SecurityVersion=u.SecurityVersion", new
                    {
                        hash = Request.Hash(req.Cookie ?? ""),
                        now
                    }).SingleOrDefault();
                    if (row == null)
                        throw new Fault(401, "UNAUTHENTICATED");
                    actor = row.UserId;
                    if (row.UsedAt != null || op == "Logout")
                    {
                        Exec("update Sessions set RevokedAt=@now where Id=@SessionId", new
                        {
                            now,
                            row.SessionId
                        });
                        return row.UsedAt != null ? Reject() : Result();
                    }
                    return Issue(User(actor), (Guid)row.SessionId, (Guid)row.Id);
                }
            case "ListSessions":
                return Result(Page(Rows("select Id,CreatedAt,ExpiresAt,cast(iif(Id=@Session,1,0) as bit) [current] from Sessions where UserId=@actor and RevokedAt is null and ExpiresAt>@now order by CreatedAt desc,Id desc", new
                {
                    req.Session,
                    actor,
                    now
                })));
            case "RevokeSession":
                Found(Exec("update Sessions set RevokedAt=@now where UserId=@actor and Id=@id", new
                {
                    actor,
                    id,
                    now
                }) == 1);
                return Result();
            case "SetupMfa":
            case "EnableMfa":
                {
                    var u = User(actor);
                    Check(!u.TwoFactorEnabled);
                    if (op == "SetupMfa")
                    {
                        Auth(hasher.VerifyHashedPassword(u, u.PasswordHash!, password) != PasswordVerificationResult.Failed);
                        var key = security.NewKey();
                        u.ProtectedKey = security.Protect(key);
                        db.SaveChanges();
                        return Result(new
                        {
                            otpauthUri = $"otpauth://totp/LedgerFlow:{Uri.EscapeDataString(u.Email!)}?secret={key}&issuer=LedgerFlow"
                        });
                    }
                    Auth(u.ProtectedKey != null && security.Verify(u.ProtectedKey, S("code"), now));
                    u.TwoFactorEnabled = true;
                    db.SaveChanges();
                    Revoke(actor);
                    return Result();
                }
            case "GetMe":
                return Result(UserView(actor));
            case "GetUser":
                return Result(UserView(id));
            case "ListUsers":
                {
                    var page = Page(Rows("select Id from AspNetUsers order by CreatedAt desc,Id desc").Select(x => UserView((Guid)x.Id)));
                    tag = null;
                    return Result(page);
                }
            case "SetUserStatus":
            case "SetUserRoles":
                {
                    Allowed(actor != id);
                    var currentRoles = Rows(Roles,new {user=id});
                    Allowed(!currentRoles.Any(r=>r.Family=="SuperAdmin"));
                    bool wasAdmin = currentRoles.Any(r=>r.Name=="Admin");
                    var u = User(id);
                    Version(u.RowVersion);
                    if (op == "SetUserStatus")
                    {
                        Valid(S("status") is "Active" or "Disabled");
                        u.Active = S("status") == "Active";
                        db.SaveChanges();
                    }
                    else
                    {
                        var ids = req.Data["roleIds"].EnumerateArray().Select(x => Request.Parse(x.ToString())).ToArray();
                        Valid(ids.Length <= 1);
                        Exec("delete AspNetUserRoles where UserId=@id", new
                        {
                            id
                        });
                        foreach (var role in ids)
                        {
                            var r = One("select Family from AspNetRoles where Id=@role", new
                            {
                                role
                            });
                            Allowed(r.Family != null && r.Family != "SuperAdmin" && (r.Family == "Customer" || u.TwoFactorEnabled));
                            Exec("insert AspNetUserRoles(UserId,RoleId) values(@id,@role)", new
                            {
                                id,
                                role
                            });
                        }
                    }
                    Check(!wasAdmin || Scalar<int>("select count(*) from AspNetUsers u join AspNetUserRoles ur on ur.UserId=u.Id join AspNetRoles r on ur.RoleId=r.Id where r.Name='Admin' and u.Active=1") > 0);
                    Revoke(id);
                    db.ChangeTracker.Clear();
                    return Result(UserView(id));
                }
            case "GetRole":
                return Result(RoleView(id));
            case "ListRoles":
                {
                    var page = Page(Rows("select Id from AspNetRoles order by CreatedAt desc,Id desc").Select(x => RoleView((Guid)x.Id)));
                    tag = null;
                    return Result(page);
                }
            case "CreateRole":
                {
                    resource = Guid.NewGuid();
                    Exec("insert AspNetRoles(Id,Name,NormalizedName,IsSystem,CreatedAt)values(@resource,@name,upper(@name),0,@now)", new
                    {
                        resource,
                        name = S("name").Trim(),
                        now
                    });
                    return Result(RoleView(resource.Value));
                }
            case "DeleteRole":
            case "SetRolePermissions":
                {
                    var r = One("select * from AspNetRoles where Id=@id", new
                    {
                        id
                    });
                    Version((byte[])r.RowVersion);
                    Allowed(!r.IsSystem);
                    var users = Rows("select UserId from AspNetUserRoles where RoleId=@id", new
                    {
                        id
                    });
                    Allowed(!users.Any(x => x.UserId == actor));
                    if (op == "DeleteRole")
                        Check(users.Count == 0);
                    Exec("delete RolePermissions where RoleId=@id", new
                    {
                        id
                    });
                    if (op == "DeleteRole")
                    {
                        Exec("delete AspNetRoles where Id=@id", new
                        {
                            id
                        });
                        return Result();
                    }
                    string? f = r.Family;
                    foreach (var x in req.Data["permissionIds"].EnumerateArray())
                    {
                        var pid = Request.Parse(x.ToString());
                        string pf = One("select Family from Permissions where Id=@pid", new
                        {
                            pid
                        }).Family;
                        f ??= pf;
                        Allowed(f == pf);
                        Exec("insert RolePermissions values(@id,@pid)", new
                        {
                            id,
                            pid
                        });
                    }
                    Exec("update AspNetRoles set Family=@f where Id=@id", new
                    {
                        f,
                        id
                    });
                    foreach (var user in users)
                        Revoke((Guid)user.UserId);
                    return Result(RoleView(id));
                }
            case "GetPermission":
                return Result(One("select * from Permissions where Id=@id", new
                {
                    id
                }));
            case "ListPermissions":
                return Result(Page(Rows("select * from Permissions order by Code")));
            case "MyPermissions":
                return Result(Page(Rows(Rights + " order by p.Code", new
                {
                    actor
                }).Where(x => Scope((string)x.Code))));
            default:
                throw new Fault(404, "NOT_FOUND");
        }
    }
}

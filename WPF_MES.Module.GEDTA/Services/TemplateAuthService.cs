using WPF_MES.Contracts;

namespace WPF_MES.Module.GEDTA.Services;

/// <summary>
/// 模板认证服务：默认放行。
/// 正式模块请替换为数据库、LDAP 或接口校验，并只在成功后返回 Success=true。
/// </summary>
internal sealed class TemplateAuthService : IAuthService
{
    public LoginResult Login(string userNo, string password)
    {
        var no = string.IsNullOrWhiteSpace(userNo) ? "TEMPLATE" : userNo.Trim();

        return new LoginResult
        {
            Success = true,
            Message = "模板认证已放行，请替换为真实认证逻辑。",
            UserNo = no,
            UserName = "模板用户",
        };
    }
}

using RdpNext.Rdp;
using S = RdpNext.App.Strings.Strings;

namespace RdpNext.App.ViewModels;

// RDP bağlantı hatasını kullanıcıya gösterilen metne çevirir.
internal static class RdpErrorText
{
    // Sebep ve ne yapılacağı. Üst 16 bit sınıf: 1 sunucunun bildirdiği (ERRINFO_*), 2 bağlanma (ERRCONNECT_*).
    public static string Reason(RdpError error, string host) => string.Format(error.Code switch
    {
        0x20004 or 0x20005 => S.FailAddress,
        0x20006 or 0x2000D => S.FailNoResponse,
        0x20007 or 0x20008 or 0x2000C or 0x2001E => S.FailSecurity,
        0x2000A or 0x20016 or 0x2001A or 0x10009 => S.FailAccessDenied,
        0x2000B => S.FailCancelled,
        0x2000E or 0x2000F or 0x20013 => S.FailPassword,
        0x20010 => S.FailRevoked,
        0x20011 => S.FailKdc,
        0x20012 => S.FailDisabled,
        0x20017 => S.FailRestricted,
        0x20018 => S.FailLocked,
        0x20019 => S.FailExpired,
        0x2001C or 0x10004 => S.FailTimeout,
        0x2001D => S.FailBooting,
        0x10005 => S.FailOtherUser,
        0x10006 => S.FailServerMemory,
        0x10007 => S.FailServerDenied,
        0x1000A => S.FailFreshCredentials,
        >= 0x10100 and <= 0x1010A => S.FailLicense,
        _ => S.FailGeneric,
    }, host);

    // FreeRDP'nin açıklaması, hata adı ve kodu.
    public static string Detail(RdpError error) => string.Format(S.FailDetail, error.Text, error.Name, error.Code);
}

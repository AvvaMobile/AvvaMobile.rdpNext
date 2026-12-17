using System.Text.Json;

namespace RdpNext.Vpn;

// Web giriş sayfasındaki kullanıcı ve parola kutularını dolduran script. Formu göndermez.
public static class SignInFill
{
    public const string UsernameFilled = "[user]";
    public const string PasswordFilled = "[password]";

    // Boş bilgi yazılmaz. Sonuç, yazılan bilgilerin işaretleridir.
    // Yalnız https sayfada, görünen ve boş kutuya yazılır (Microsoft sayfası ilk adımda gizli bir parola kutusu taşır).
    public static string Script(string username, string password) => $$"""
        (() => {
          if (location.protocol !== 'https:') return '';
          const find = selector => [...document.querySelectorAll(selector)].find(e => {
            const box = e.getBoundingClientRect();
            return box.width > 0 && box.height > 0 && e.tabIndex >= 0 && !e.disabled && !e.readOnly
              && e.getAttribute('aria-hidden') !== 'true' && getComputedStyle(e).visibility === 'visible';
          });
          const fill = (selector, value, mark) => {
            const e = value && find(selector);
            if (!e || e.value) return '';
            Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(e, value);
            e.dispatchEvent(new Event('input', { bubbles: true }));
            e.dispatchEvent(new Event('change', { bubbles: true }));
            return mark;
          };
          return fill('input[type=email], input[autocomplete~=username], input[name=loginfmt], input[name=username i]', {{JsonSerializer.Serialize(username)}}, '{{UsernameFilled}}')
            + fill('input[type=password]:not([autocomplete=new-password])', {{JsonSerializer.Serialize(password)}}, '{{PasswordFilled}}');
        })()
        """;
}

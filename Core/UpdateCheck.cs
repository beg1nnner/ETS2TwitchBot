using System;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace EtsBot;
public static class UpdateCheck
{
    public sealed record Result(string Message,string? Url);
    public static async Task<Result> CheckAsync(string repository)
    {
        repository=(repository??"").Trim();
        if(!Regex.IsMatch(repository,@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) return new("Укажи GitHub owner/repository в настройках",null);
        try
        {
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)};
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ETS2TwitchBot/"+Installer.Version);
            using var response=await http.GetAsync("https://api.github.com/repos/"+repository+"/releases/latest");
            response.EnsureSuccessStatusCode();
            using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            string tag=doc.RootElement.GetProperty("tag_name").GetString()??"";
            if(!Version.TryParse(tag.TrimStart('v','V'),out var latest)) return new("Не удалось распознать версию: "+tag,null);
            return latest>Version.Parse(Installer.Version)
                ?new("Доступна версия "+latest,"https://github.com/"+repository+"/releases/latest")
                :new("Установлена актуальная версия "+Installer.Version,null);
        }
        catch(Exception ex){return new("Проверка обновлений: "+ex.Message,null);}
    }
}

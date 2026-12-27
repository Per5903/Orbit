using System;
using System.Text.RegularExpressions;

// Only return a relative path to Browser.Go. Never preserve an untrusted host,
// game slug, arbitrary query parameter, fragment, or the user's input string.
internal static class PartyInvite {
    const string Origin="https://www.roblox.com/";
    const string Invalid="Нужна полная ссылка на частный сервер с www.roblox.com. Проверьте формат приглашения.";
    const string ShareCode=@"(?<token>[0-9A-Fa-f]{32})";
    static readonly Regex Share=new Regex(
        @"\Ashare\?(?:code="+ShareCode+@"&type=Server|type=Server&code="+ShareCode+@")\z",
        RegexOptions.CultureInvariant);
    static readonly Regex PlaceInvite=new Regex(
        @"\Agames/(?<place>[1-9][0-9]{0,18})(?:/[A-Za-z0-9_-]{1,200})?/?\?privateServerLinkCode=(?<token>[0-9]{32})\z",
        RegexOptions.CultureInvariant);

    internal static bool TryParse(string input,string selectedPlace,out string relativePath,out string error){
        relativePath="";
        error=Invalid;
        if(String.IsNullOrEmpty(selectedPlace)||Storage.Place(selectedPlace)!=selectedPlace){
            error="Сначала выберите игру.";
            return false;
        }
        // Check the original spelling, before any URL normalization. No credentials,
        // ports, encoded separators, Unicode lookalikes, control characters or redirects.
        if(String.IsNullOrEmpty(input)||input.Length>512||!input.StartsWith(Origin,StringComparison.OrdinalIgnoreCase))return false;
        foreach(char ch in input)if(ch<'!'||ch>'~')return false;
        string path=input.Substring(Origin.Length);
        var shared=Share.Match(path);
        if(shared.Success){
            // A share URL contains no place ID. The destination must be checked on Roblox.
            relativePath="share?code="+shared.Groups["token"].Value+"&type=Server";
        }else{
            var link=PlaceInvite.Match(path);
            if(!link.Success)return false;
            if(link.Groups["place"].Value!=selectedPlace){
                error="В приглашении указана другая игра. Сверьте Place ID.";
                return false;
            }
            relativePath="games/"+selectedPlace+"?privateServerLinkCode="+link.Groups["token"].Value;
        }
        error="";
        return true;
    }
}

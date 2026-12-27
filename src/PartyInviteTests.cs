using System;
using System.Security;

partial class Orbit {
    // All values are synthetic. These checks do not read or open the system clipboard.
    static void PartyInviteTests(Action<bool,string> check){
        const string host="https://www.roblox.com/";
        string token=new string('b',31)+"A",legacy=new string('4',32);
        string share="share?code="+token+"&type=Server";
        string game="games/1818?privateServerLinkCode="+legacy;
        string path,error;
        check(PartyInvite.TryParse(host+share,"1818",out path,out error)&&path==share&&error=="",
              "A server invitation becomes a relative Roblox path");
        check(PartyInvite.TryParse("HTTPS://WWW.ROBLOX.COM/share?type=Server&code="+token,"1818",out path,out error)&&path==share,
              "Canonical share parameter order preserves the opaque token");
        check(PartyInvite.TryParse(host+game,"1818",out path,out error)&&path==game&&
              PartyInvite.TryParse(host+"games/1818/Mock-Game_1/?privateServerLinkCode="+legacy,"1818",out path,out error)&&path==game,
              "Legacy links match the chosen place and discard the game slug");
        check(!PartyInvite.TryParse(host+game,"1819",out path,out error)&&path==""&&error!=""&&!error.Contains(legacy),
              "A different place is rejected without echoing the private link");
        check(!PartyInvite.TryParse(host+share,"0",out path,out error)&&
              !PartyInvite.TryParse(host+share,"1818?x=3",out path,out error)&&
              !PartyInvite.TryParse(host+share,null,out path,out error)&&
              !PartyInvite.TryParse(host+game,host+"games/1818",out path,out error),
              "Only a selected numeric place ID is accepted");
        var rejected=new[]{
            null,"","username:placeholder","https://u:p@www.roblox.com/"+share,
            "https://www.roblox.com@example.invalid/"+share,"https://www.roblox.com.example.invalid/"+share,
            "https://www.roblox.com:443/"+share,"https://roblox.com/"+share,"http://www.roblox.com/"+share,
            "https://www.rоblox.com/"+share, // Cyrillic о
            "https://www.roblox.com\\"+share,host+"login?next="+share,host+"../"+share,
            host+share+"\n",host+share+"#data",host+share+"&code="+token,
            host+share+"&type=Server",host+share+"&extra=value",host+share+" ",
            host+"share?type=Experience&code="+token,host+"share?code="+token,
            host+"share?code="+token.Substring(1)+"&type=Server",
            host+"share?code="+token+"a&type=Server",host+"share?code="+new string('z',32)+"&type=Server",
            host+"share?code="+token.Substring(1)+"%62&type=Server",
            host+"games/01818?privateServerLinkCode="+legacy,host+"games/1818/../?privateServerLinkCode="+legacy,
            host+"games/1818//?privateServerLinkCode="+legacy,host+"games/1818/%2f?privateServerLinkCode="+legacy,
            host+"games/1818/A/B?privateServerLinkCode="+legacy,host+game+"&privateServerLinkCode="+legacy,
            host+game+"&redirect=https://example.invalid",host+game+"9",host+game.Substring(0,game.Length-1),
            host+"games/1818?privateServerLinkCode="+token,host+new string('a',550)
        };
        bool all=true;
        foreach(string value in rejected){
            bool parsed=PartyInvite.TryParse(value,"1818",out path,out error);
            all&=!parsed&&path==""&&error!=""&&!error.Contains(token)&&!error.Contains(legacy);
        }
        check(all,"Reject credential forms, spoofed domains, redirects, malformed server tokens and duplicate parameters");
        Func<string,bool> valid=delegate(string text){
            using(var value=new SecureString()){
                foreach(char ch in text)value.AppendChar(ch);
                value.MakeReadOnly();
                return ValidPartyCode(value);
            }
        };
        check(valid("A7x")&&valid("Mock_1-r")&&valid(new string('m',PartyCodeLimit)),
              "GPO form preserves case and bounds without persistence");
        check(!ValidPartyCode(null)&&!valid("")&&!valid("--_")&&!valid("xy")&&!valid(" abc")&&!valid("name:placeholder")&&
              !valid("x/y")&&!valid("１２３")&&!valid("aa\0xx")&&!valid("abc\n")&&!valid(new string('m',PartyCodeLimit+1)),
              "Reject malformed game codes, excess input and credentials");
        var owner=new IntPtr(7);
        check(PartyClipboard.StillOwned(owner,10,owner,10)&&
              !PartyClipboard.StillOwned(owner,10,owner,11)&&!PartyClipboard.StillOwned(owner,10,new IntPtr(9),10)&&
              !PartyClipboard.StillOwned(owner,10,IntPtr.Zero,10)&&!PartyClipboard.StillOwned(IntPtr.Zero,10,IntPtr.Zero,10)&&
              !PartyClipboard.StillOwned(owner,0,owner,0)&&!PartyClipboard.StillOwned(owner,UInt32.MaxValue,owner,1),
              "Clipboard cleanup requires the original owner and an unchanged nonzero sequence");
    }
}

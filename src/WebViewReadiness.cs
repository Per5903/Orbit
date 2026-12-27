using System;
using System.IO;
using System.Reflection;

internal static class WebViewReadiness {
    const string Missing = "Для входа установите Microsoft Edge WebView2 Runtime и заново откройте Orbit. Каталог работает без браузера.";
    const string Broken = "Не удалось загрузить компоненты WebView2. Распакуйте весь архив Orbit для Windows x64 в одну папку.";
    const string Unavailable = "Не удалось проверить WebView2. Проверьте установку Microsoft Edge WebView2 Runtime и права доступа.";
    internal static string Check(Func<string> readVersion){
        try {
            return String.IsNullOrWhiteSpace(readVersion()) ? Missing : "";
        } catch(Exception error) {
            while((error is TargetInvocationException || error is TypeInitializationException) && error.InnerException!=null)
                error=error.InnerException;
            if(error.GetType().FullName=="Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException")return Missing;
            if(error is DllNotFoundException || error is BadImageFormatException || error is EntryPointNotFoundException ||
                error is FileNotFoundException || error is FileLoadException || error is TypeLoadException)return Broken;
            return Unavailable;
        }
    }
}

partial class Orbit {
    void WebReadinessTests(){
        string absent=WebViewReadiness.Check(()=>null);
        Check(absent.Contains("Runtime")&&WebViewReadiness.Check(()=>"  ")==absent&&WebViewReadiness.Check(()=>"123.0.0.0")=="",
            "A missing browser runtime gets specific installation guidance");
        var missing=new Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException("fixture");
        Check(WebViewReadiness.Check(delegate{throw new TargetInvocationException(missing);})==absent,
            "The SDK runtime-not-found exception does not expose a path");
        string broken=WebViewReadiness.Check(delegate{throw new DllNotFoundException("fixture");});
        Check(broken!=absent&&broken.Contains("архив")&&
            broken==WebViewReadiness.Check(delegate{throw new BadImageFormatException();})&&
            !WebViewReadiness.Check(delegate{throw new UnauthorizedAccessException("fixture");}).Contains("fixture"),
            "Damaged distribution files are distinguished from runtime absence and access errors");
    }
}

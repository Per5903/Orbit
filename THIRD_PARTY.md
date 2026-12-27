# Third-party components

Orbit is an independent project. Roblox, the Roblox logo, Roblox Player, Microsoft Edge and WebView2 are the property of their respective owners. Orbit does not bundle Roblox Player or the Edge browser.

The build uses [Microsoft.Web.WebView2 version 1.0.2903.40](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.2903.40) from the NuGet repository. Windows distributions include Microsoft.Web.WebView2.Core.dll, Microsoft.Web.WebView2.Wpf.dll and WebView2Loader.dll for x64. The SDK's original license and notice are included in each Windows distribution as WebView2-LICENSE.txt and WebView2-NOTICE.txt.

The [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) is installed separately. .NET Framework and Windows components come from the user's Windows installation. The public screenshots are rendered from local test fixtures.

Both Windows executables embed the unmodified static Inter Regular, Inter SemiBold and Inter Display Bold TTF files from [Inter 4.1](https://github.com/rsms/inter/releases/tag/v4.1). Copyright (c) 2016 The Inter Project Authors. See [Inter-LICENSE.txt](src/fonts/Inter-LICENSE.txt) for the SIL Open Font License 1.1. The build copies this notice next to both executables. No system font installation is required.

The third-party terms apply to their respective components. No separate open-source license for Orbit itself has been selected.

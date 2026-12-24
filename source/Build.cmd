@echo off
setlocal
pushd "%~dp0"
set "net=%windir%\Microsoft.NET\Framework64\v4.0.30319"
set "refs=System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,UIAutomationClient.dll,UIAutomationTypes.dll,UIAutomationProvider.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll"
set "src=Relay.cs Face.cs Order.cs Sessions.cs Locate.cs Switch.cs Progress.cs Appearance.cs Artwork.cs Look.cs Place.cs Recall.cs Past.cs Apps.cs Agents.cs Reach.cs"
"%net%\csc.exe" /nologo /optimize+ /warn:4 "/lib:%net%\WPF" /r:%refs% /codepage:65001 /target:winexe /main:Relay.Dock /win32icon:Relay.ico /win32manifest:app.manifest /resource:..\themes.json,themes.json /out:..\Relay.exe %src%
set "status=%errorlevel%"
popd
exit /b %status%

param([switch]$Test,[switch]$Stage)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $refs = @("PresentationCore","PresentationFramework","WindowsBase") | ForEach-Object {"/reference:$fx\WPF\$_.dll"}
    $refs += @("System.Xaml","System.Drawing","System.Windows.Forms","System.Web","System.Web.Extensions","System.Security","System.Net.Http","Microsoft.CSharp") | ForEach-Object {"/reference:$fx\$_.dll"}
    $refs += @('/reference:lib\ICSharpCode.AvalonEdit.dll','/resource:lib\ICSharpCode.AvalonEdit.dll,editor.dll','/resource:lib\AvalonEdit-LICENSE.txt,AvalonEdit-LICENSE.txt')
    $refs += @('/resource:lib\markdown-it.min.js,markdown-it.js','/resource:lib\markdown-it-LICENSE.txt,markdown-it-LICENSE.txt','/resource:MarkdownPrint.html,markdown-print.html')
    $refs += @("/reference:$fx\System.Runtime.dll","/reference:$fx\System.Runtime.WindowsRuntime.dll","/reference:$fx\System.Runtime.InteropServices.WindowsRuntime.dll","/reference:$fx\System.Threading.Tasks.dll","/reference:$env:windir\System32\WinMetadata\Windows.ApplicationModel.winmd","/reference:$env:windir\System32\WinMetadata\Windows.Foundation.winmd")
    $refs += @("Windows.Data","Windows.Storage","Windows.Graphics") | ForEach-Object {"/reference:$env:windir\System32\WinMetadata\$_.winmd"}
    $files = Get-ChildItem -Filter '*.cs' | Select-Object -ExpandProperty Name
    $output = if ($Stage) { 'Tests\FlashKit.exe' } else { 'FlashKit.exe' }
    $options = @('/target:winexe',"/out:$output",'/win32icon:FlashKit.ico')
    if ($Test) {
        & "$fx\csc.exe" /nologo /target:winexe /out:Tests\Probe.exe Tests\Probe.cs
        if ($LASTEXITCODE -ne 0) {throw 'Test fixture compile failed'}
        $options = @('/target:exe','/out:Tests\Check.exe','/main:FlashKit.Check','Tests\Check.cs')
    }
    & "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /platform:anycpu @refs @options @files
    if ($LASTEXITCODE -ne 0) {throw 'Compile failed'}
    if ($Test) {
        & '.\Tests\Check.exe'
        if ($LASTEXITCODE -ne 0) {throw 'Tests failed'}
    }
} finally { Pop-Location }

param([string]$Mode='release')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$opts=@('/nologo','/optimize+','/codepage:65001','/platform:anycpu','/utf8output')
foreach($lib in 'WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','System.Xaml','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Core','System','System.Xml','System.Net.Http'){
    $opts+="/r:$fw\$lib.dll"
}
$code=@('src\Core.cs','src\Engine.cs','src\Bilingual.cs')
if($Mode -eq 'test'){
    $opts+='/target:exe','/out:qa\unit.exe'
    $code+='qa\CheckCore.cs'
}else{
    $opts+='/resource:src\Main.xaml,Main.xaml','/resource:src\Row.xaml,Row.xaml','/win32manifest:src\app.manifest'
    if(Test-Path -LiteralPath src\app.ico){$opts+='/win32icon:src\app.ico','/resource:src\app.ico,app.ico'}
    $code+='src\App.cs'
    if($Mode -eq 'preview'){
        $opts+='/target:exe','/define:PREVIEW','/out:qa\preview.exe'
        $code+='qa\Preview.cs'
    }else{
        $opts+='/target:winexe','/out:StudyDrop.exe'
    }
}
& "$fw\csc.exe" @opts @code
if($LASTEXITCODE -ne 0){throw 'Build failed'}



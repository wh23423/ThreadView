#requires -Version 7.2
using namespace System.Security.Cryptography
param([string]$Installer,[switch]$Initialize)
$ErrorActionPreference='Stop'
$keyName='ThreadView.Release.1'
$publicFile=Join-Path $PSScriptRoot '../src/UpdateKey.pem'
if($Initialize){
    if(Test-Path $publicFile){throw 'Public key already exists. Refusing to replace it.'}
    if(![CngKey]::Exists($keyName)){
        $options=[CngKeyCreationParameters]::new()
        $options.KeyUsage=[CngKeyUsages]::Signing
        $options.ExportPolicy=[CngExportPolicies]::None
        $options.Parameters.Add([CngProperty]::new('Length',[BitConverter]::GetBytes([int]3072),[CngPropertyOptions]::None))
        [CngKey]::Create([CngAlgorithm]::Rsa,$keyName,$options).Dispose()
    }
}
$key=[CngKey]::Open($keyName)
$rsa=[RSACng]::new($key)
try{
    if($Initialize){[IO.File]::WriteAllText($publicFile,$rsa.ExportSubjectPublicKeyInfoPem());return}
    if([IO.File]::ReadAllText($publicFile).Replace("`r",'').Trim() -ne $rsa.ExportSubjectPublicKeyInfoPem().Replace("`r",'').Trim()){throw 'Key mismatch'}
    $file=[IO.File]::OpenRead((Resolve-Path -LiteralPath $Installer).Path)
    try{$signature=$rsa.SignData($file,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pss)}finally{$file.Dispose()}
    [IO.File]::WriteAllBytes("$Installer.sig",$signature)
}finally{$rsa.Dispose();$key.Dispose()}

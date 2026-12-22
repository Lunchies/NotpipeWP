param([string]$Path)
# Marks the built .xap as a 8.0 app (no AppxManifest needed) so that it installs with CMD Injector.
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Patch($zip, $name, $from, $to) {
    $e = $zip.GetEntry($name)
    if ($e -eq $null) { throw "no $name in xap" }
    $s = $e.Open()
    $ms = New-Object System.IO.MemoryStream
    $s.CopyTo($ms)
    $s.Dispose()
    $t = [System.Text.Encoding]::UTF8.GetString($ms.ToArray())
    if ($t.IndexOf($from) -lt 0) { return }
    $t = $t.Replace($from, $to)
    $e.Delete()
    $n = $zip.CreateEntry($name)
    $o = $n.Open()
    $b = [System.Text.Encoding]::UTF8.GetBytes($t)
    $o.Write($b, 0, $b.Length)
    $o.Dispose()
}

$zip = [System.IO.Compression.ZipFile]::Open($Path, 'Update')
try {
    Patch $zip 'WMAppManifest.xml' 'AppPlatformVersion="8.1"' 'AppPlatformVersion="8.0"'
    Patch $zip 'AppManifest.xaml' 'RuntimeVersion="6.7.50308.0"' 'RuntimeVersion="4.7.50308.0"'
} finally {
    $zip.Dispose()
}

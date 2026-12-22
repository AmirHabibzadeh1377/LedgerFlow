param([string]$Archive = "$HOME/Downloads/IRANYekanX(Pro).zip")
$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot '../web/admin/public/fonts/iranyekanx'
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    foreach ($weight in 'Regular','Medium','DemiBold','Bold','ExtraBold','Black') {
        $name = "IRANYekanXFaNum-$weight.woff2"
        $entry = $zip.GetEntry("IRANYekanX(Pro)/Farsi numerals/Webfonts/Woff2/$name")
        if (!$entry) { throw "Missing $name" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $folder $name),$true)
    }
} finally { $zip.Dispose() }

param(
  [Parameter(Mandatory = $true)][string]$Path,             # .vtt input
  [string]$Fixture = '',                                   # fixture title to render (exact match)
  [ValidateSet('html','md')][string]$Format = 'html',      # output format
  [switch]$Direct,                                         # use the direct HTML stylesheet
  [switch]$NoOpen,
  [switch]$EmitVttx                                        # stop after extractor emits the intermediate XML
)
$ErrorActionPreference = 'Stop'

# ---------- resolve paths ----------
$src = (Resolve-Path -LiteralPath $Path).Path
$dir = Split-Path $src -Parent
if ($EmitVttx -and $Direct) { throw 'Choose either -Direct or -EmitVttx.' }
$tools = Join-Path $PSScriptRoot '..\VttTools'
if (-not (Test-Path -LiteralPath $tools -PathType Container)) {
  # Older installs placed the script alongside the VttTools directory.
  $tools = Join-Path $PSScriptRoot 'VttTools'
}

$intPath = Join-Path $dir ([IO.Path]::GetFileNameWithoutExtension($src) + '_intermediate.xml')
$outExt  = if ($Format -eq 'md') { '.md' } else { '.html' }
$safeFx  = if ($Fixture) { ($Fixture -replace '[^\w\-]+','_') } else { '' }
$outPath = Join-Path $dir (
  [IO.Path]::GetFileNameWithoutExtension($src) + ($(if($safeFx){"_$safeFx"}else{""})) + $outExt
)

# ---------- hardened XSLT settings ----------
$xsltSettings = New-Object System.Xml.Xsl.XsltSettings($false, $false)  # no document(), no script
$nullResolver = $null                                                   # no external fetches
$readerSettings = New-Object System.Xml.XmlReaderSettings
$readerSettings.DtdProcessing    = 'Prohibit'
$readerSettings.IgnoreWhitespace = $false
$readerSettings.XmlResolver      = $null

# ---------- compile helper ----------
function Compile-Xslt([string]$xslPath) {
  $x = New-Object System.Xml.Xsl.XslCompiledTransform($true)
  try {
    $x.Load($xslPath, $xsltSettings, $nullResolver)
    return $x
    } catch {
      $e  = $_.Exception
      $xe = if ($e.InnerException) { $e.InnerException } else { $e }
      Write-Host ("XSLT load error in {0}: {1}" -f $xslPath, $xe.Message) -ForegroundColor Red
      if ($xe -is [System.Xml.Xsl.XsltException]) {
        Write-Host ("URI: {0}`nLine: {1}  Col: {2}" -f $xe.SourceUri, $xe.LineNumber, $xe.LinePosition) -ForegroundColor Yellow
      }
      throw
    }

}

function Invoke-VttTransform($stylesheet, $source, $destination, $parameters) {
  $transform = Compile-Xslt (Join-Path $tools $stylesheet)
  $reader = [System.Xml.XmlReader]::Create($source, $readerSettings)
  try {
    # Keep an existing report intact if parsing or transformation fails.
    $temp = Join-Path $dir ([IO.Path]::GetRandomFileName())
    $stream = [IO.File]::Open($temp, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try {
      try {
        $transform.Transform($reader, $parameters, $stream)
      } finally {
        $stream.Dispose()
      }
      [IO.File]::Copy($temp, $destination, $true)
    } finally {
      [IO.File]::Delete($temp)
    }
  } finally {
    $reader.Dispose()
  }
}

# ---------- choose pipeline ----------
if ($EmitVttx -or ($Format -eq 'html' -and -not $Direct)) {
  Invoke-VttTransform 'vtest-extract.xsl' $src $intPath $null
  if ($EmitVttx) {
    Write-Host "Wrote $intPath"
    return
  }
  $renderInput = $intPath
  $stylesheet = 'vttx-to-html.xsl'
} else {
  $renderInput = $src
  $stylesheet = if ($Format -eq 'md') { 'vtest-to-markdown.xsl' } else { 'vtest-to-html.xsl' }
}

$renderArgs = New-Object System.Xml.Xsl.XsltArgumentList
if ($Fixture) { $renderArgs.AddParam('fixture','', $Fixture) }
Invoke-VttTransform $stylesheet $renderInput $outPath $renderArgs
Write-Host "Wrote $outPath"
if ($Format -eq 'html' -and -not $NoOpen) { Start-Process -FilePath $outPath }

$ErrorActionPreference = 'Stop'
$runner = Join-Path $PSScriptRoot '..\powershell\Show-Vtt.ps1'
$work = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())))
$source = Join-Path $work.FullName 'comparison.vtt'
$report = Join-Path $work.FullName 'comparison_Bench.html'
try {
  Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'fixtures\comparison.vtt') -Destination $source
  & $runner $source -EmitVttx
  [xml]$xml = [IO.File]::ReadAllText((Join-Path $work.FullName 'comparison_intermediate.xml'))
  if ($xml.vttx.fixture.fixture.title -cne 'Bench') { throw 'Lost nested fixture' }

  & $runner $source -NoOpen
  $listing = [IO.File]::ReadAllText((Join-Path $work.FullName 'comparison.html'))
  if ($listing -notmatch '(?s)Outer.*Bench.*WAIT\s*37\s*ms.*unhandled: future_action.*WAIT\s*2\s*min') {
    throw 'Missing VTTX fixture, wait or unknown step'
  }

  & $runner $source -Direct -Fixture Bench -NoOpen
  $html = [IO.File]::ReadAllText($report)
  if ($html -match 'Outer|<script>' -or $html -notmatch 'Quiet &amp; &lt;script') {
    throw 'Incorrect fixture selection or escaping'
  }
  $visible = ($html -replace '<[^>]*>', ' ') -replace '\s+', ' '
  if ($visible -notmatch 'WAIT *37 *ms.*PulseLevel *== *0.*Unsupported.*FUTURE_ACTION') {
    throw 'Incorrect HTML step order, comparison or fallback'
  }

  & $runner $source -Format md -Fixture Bench
  $md = [IO.File]::ReadAllText((Join-Path $work.FullName 'comparison_Bench.md'))
  if ($md -match 'Outer' -or $md -notmatch 'PulseLevel[^\r\n]*== 0') { throw 'Lost Markdown comparison' }

  [IO.File]::WriteAllText($source, '<!DOCTYPE tt><tt/>')
  try {
    & $runner $source -Direct -Fixture Bench -NoOpen
    throw 'Accepted a DTD'
  } catch {
    if ($_.Exception.GetBaseException() -isnot [Xml.XmlException]) { throw }
  }
  if ([IO.File]::ReadAllText($report) -cne $html) { throw 'Damaged prior report' }

  $demo = Join-Path $work.FullName 'lighting.vtt'
  Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\examples\demo_generic_automotive.vtt') -Destination $demo
  & $runner $demo -Format md -Fixture 'Cabin lighting'
  $lighting = [IO.File]::ReadAllText((Join-Path $work.FullName 'lighting_Cabin_lighting.md'))
  $values = [regex]::Matches($lighting, 'SET [^\r\n]*DoorOpen[^\r\n]* = ([01])') |
    ForEach-Object { $_.Groups[1].Value }
  if (($values -join ',') -ne '0,1,0') { throw 'Lost direct SET constants or changed door input order' }
  Write-Host 'Rendering checks passed'
} finally {
  $work.Delete($true)
}

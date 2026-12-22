# Build the viewer first with dotnet build viewer -c Release
$ErrorActionPreference = 'Stop'
$cli = Join-Path $PSScriptRoot '..\viewer\bin\Release\net9.0\Viewer.dll'
$fixture = Join-Path $PSScriptRoot 'fixtures\structure.vtt'
$work = [IO.Directory]::CreateTempSubdirectory('viewer-')
$out = Join-Path $work.FullName 'review.html'
$inputFile = Join-Path $work.FullName 'sample.vtt'
function Assert-Review([bool]$ok, [string]$message) {
    if (-not $ok) { throw $message }
}
function Read-Review([string]$file) {
    dotnet $cli render $file $out | Out-Host
    Assert-Review ($LASTEXITCODE -eq 0) 'Render failed'
    [IO.File]::ReadAllText($out)
}
try {
    $html = Read-Review $fixture
    Assert-Review ($html -ceq (Read-Review $fixture)) 'Output was not deterministic'
    [xml]$doc = $html
    $tags = $doc.SelectNodes('//details') | ForEach-Object { $_.GetAttribute('data-tag') }
    $expected = 'ttroot tt tc tg tf preparation wait tc if compare for loopvar future_step elseif while break else foreach ttfunction tf ts tc wait tttestcase tc completion {urn:other}unknown ttlib tc_definitions tc_definition function_definitions function_definition ts_definitions ts_definition'
    Assert-Review (($tags -join ' ') -ceq $expected) 'Missing or reordered entries'
    $cases = $doc.SelectNodes('//details[@data-tag="tc"]/summary')
    Assert-Review (($cases.InnerText -join '|') -match 'Standalone.*Before.*Child.*After') 'Case order'
    Assert-Review ($doc.SelectNodes('//script').Count -eq 0) 'Executable markup'
    $links = $doc.SelectNodes('//nav//a')
    Assert-Review ($links.Count -gt 0) 'Missing index'
    foreach ($link in $links) {
        $id = $link.GetAttribute('href').TrimStart('#')
        Assert-Review ($doc.SelectNodes("//details[@id='$id']").Count -eq 1) 'Missing or duplicate navigation target'
    }
    Assert-Review ($doc.SelectNodes('//nav/p/a[text()="future_step (1)"]').Count -eq 1) 'Warning breakdown'
    Assert-Review ($doc.SelectNodes('//details[@data-tag="future_step"]/ancestor-or-self::details[not(@class="warning-path")]').Count -eq 0) 'Warning context hidden'
    Assert-Review ($doc.SelectNodes('//details[@data-tag="tc" and @class="warning-path"]/summary[contains(., "After")]').Count -eq 0) 'Clean case included in warnings'
    Assert-Review ($doc.SelectSingleNode('//details[@data-tag="future_step"]/pre').InnerText.Contains('&lt;script&gt;')) 'Missing source'
    foreach ($pattern in @(
        '//details[@data-tag="tf" and @data-status="Inactive"]/summary/span[text()="Inactive"]',
        '//details[@data-tag="ts"]/details[@data-tag="tc" and @data-status="Inherited"]/summary/span[text()="Inactive parent"]',
        '//details[@data-tag="tc" and @data-status="Inherited"]/details[@data-tag="wait" and @data-status="Inactive"]',
        '//details[@data-tag="tc" and @data-status="Normal"]/summary[contains(., "After")]',
        '//details[@data-tag="function_definition" and @data-status="Unknown"]/summary[contains(., "Later")]',
        '//details[@data-tag="future_step"]/summary/span[text()="Unsupported"]',
        '//details[@data-tag="tttestcase"]/summary[contains(., "unresolved call")]',
        '//details[@data-tag="preparation"]/details/summary[contains(., "4 s")]'
    )) { Assert-Review ($null -ne $doc.SelectSingleNode($pattern)) $pattern }

    [xml]$values = Read-Review (Join-Path $PSScriptRoot 'fixtures\values.vtt')
    $rows = $values.SelectNodes('//span[@data-kind="Assignment"]')
    Assert-Review ($rows.Count -eq 7) 'Assignment count'
    $checks = @(
        'SysVar Bench::Dial::Scale::7 ← 0',
        '$delay (declared in Test case) ← 0023',
        'Signal Lab::Meter ← Low & slow (value table)',
        '$copy (declared in Test case) ← Signal Gauge.Needle (short path)',
        '$absent (unresolved variable) ← <script>&',
        'Unknown|path (unrecognized object path) ← 45 (expression · not evaluated)',
        '$copy (declared in Test case) ← Missing or multiple operands'
    )
    for ($i = 0; $i -lt $checks.Count; $i++) {
        Assert-Review ($rows[$i].InnerText -ceq $checks[$i]) "Assignment $i"
    }
    Assert-Review ($values.SelectNodes('//script').Count -eq 0) 'Unescaped value'
    Assert-Review ($values.SelectNodes('//details[@data-tag="set"]/summary/span[@class="warn"]').Count -eq 1) 'SET uncertainty'
    $durations = $values.SelectNodes('//span[@data-kind="Duration"]')
    Assert-Review ($durations[0].InnerText -ceq '$delay ms (declared in Test case)') 'Local variable shadowing'
    Assert-Review ($durations[1].InnerText -ceq '0.010 ms (default)') 'Wait default or changed precision'
    Assert-Review ($durations[2].InnerText -ceq '$delay s (declared in Test table)') 'Outer variable lookup'
    Assert-Review ($durations[3].InnerText -ceq '$duplicate ms (ambiguous declaration)') 'Ambiguous variable'
    Assert-Review ($durations[4].InnerText -ceq '$delay ms (declared in Test table)') 'Premature shadowing'
    Assert-Review ($durations[5].InnerText -ceq '$later ms (unresolved variable · declaration outside visible scope)') 'Forward reference silently resolved'
    Assert-Review ($durations[6].InnerText -ceq '$delay ms (declared in Test case)') 'Local declaration not visible'
    Assert-Review ($values.SelectNodes('//span[@data-kind="Declaration"]')[1].InnerText -ceq '$delay (int) initially 16') 'Declaration'

    [xml]$monitor = Read-Review (Join-Path $PSScriptRoot 'fixtures\monitoring.vtt')
    $steps = $monitor.SelectNodes('//details[@data-tag="for"]/details/summary/span[@data-kind="Option"]')
    Assert-Review (($steps.InnerText -join '|') -ceq '$tick|int|8|0|-2') 'Loop bounds and direction'
    $logic = $monitor.SelectSingleNode('//details[@data-tag="condition"]/summary')
    Assert-Review ($logic.InnerText.Contains('AND') -and ($logic.SelectNodes('span').InnerText -join '|') -ceq '$tick (loop variable) > 1|$tick (loop variable) <= 6') 'Compound condition'
    $nested = $monitor.SelectSingleNode('//details[@data-tag="foreach"]')
    Assert-Review ($nested.InnerText -match 'Readings \(structured list\).*' -and
        $nested.SelectSingleNode('.//details[@data-tag="report"]/summary').InnerText -match 'tick .loop variable.*sample .loop variable') 'Nested loop scope'
    Assert-Review ($monitor.SelectNodes('//details[@data-tag="report"]/summary[contains(., "unresolved variable")]').Count -eq 1) 'Loop scope leaked'
    $watch = $monitor.SelectNodes('//details[@data-tag="tc"]')[1].SelectNodes('details/summary')
    Assert-Review ($watch[0].InnerText -match '2.50 s.*Signal Demo::Level') 'Signal timeout'
    Assert-Review ($watch[1].InnerText -match 'Check ID unspecified.*Node Test / Link / Meter.*415 ms') 'Node monitor'
    Assert-Review ($watch[2].InnerText -match 'pulse-count.*Pulse.*Level = 0.*Echo.*Minimum 0.*Maximum 3.*12 ms') 'PDU and count limits'
    Assert-Review ($watch[3].InnerText.Contains('pulse-count') -and $watch[4].InnerText.Contains('steady')) 'Monitor ID'
    Assert-Review ($watch[5].InnerText -match 'Incomplete.*unspecified') 'Missing deactivation ID'
    $fault = $monitor.SelectNodes('//details[@data-tag="faultmem_dtcs"]/summary')
    Assert-Review ($fault[0].InnerText -match 'Target Simulator.*test failed true.*pending false.*Mandatory 001AB2.*NotAllowed 003CD4') 'Fault status or code order'
    Assert-Review ($fault[1].InnerText -match 'mandatory \(default\) 007ABC') 'Default occurrence'
    Assert-Review ($fault[2].InnerText -match 'Incomplete.*invalid occurrence.*009AAA') 'Malformed occurrence received default'
    [xml]$referenceDoc = Read-Review (Join-Path $PSScriptRoot 'fixtures\references.vtt')
    $bindings = $referenceDoc.SelectNodes('//details[@data-tag="set"]/summary')
    Assert-Review ($bindings[0].InnerText -match 'Symbol \$row.Output \(loop member of BenchPlan · field unverified\) ← \$row.Demand') 'Structured assignment binding'
    Assert-Review ($bindings[1].InnerText.Contains('Symbol $pin (declared in Function definition)')) 'Symbol parameter binding'
    Assert-Review ($referenceDoc.SelectSingleNode('//details[@data-tag="awaitsignalsavailable"]/summary').InnerText.Contains('Symbol $row.Feedback (loop member of BenchPlan')) 'Monitor member binding'
    $referenceReports = $referenceDoc.SelectNodes('//details[@data-tag="report"]/summary')
    Assert-Review ($referenceReports[0].InnerText.Contains('unresolved loop member')) 'Scalar loop shadowing'
    Assert-Review ($referenceReports[1].InnerText.Contains('unresolved loop member')) 'Malformed dotted name'
    Assert-Review ($referenceReports[2].InnerText.Contains('unresolved variable')) 'Member leaked outside loop'
    Assert-Review ($referenceReports[3].InnerText -match 'RampEnd \(scalar parameter\).*EnvVar Sandbox::Current.*Equipment \(variant property\)') 'Parameter and environment paths'
    Assert-Review ($referenceReports[4].InnerText.Contains('$SymbolRef|x|row.Output (unrecognized object path)')) 'Malformed symbol token'
    Assert-Review ($referenceReports[5].InnerText.Contains('unresolved symbol · declaration outside visible scope')) 'Sibling parameter leaked'
    Assert-Review ($referenceReports[6].InnerText.Contains('unresolved variable · similar spelling with different case')) 'Case-only match silently resolved'
    $tableCalls = $referenceDoc.SelectNodes('//details[@data-tag="ttfunction"]')
    Assert-Review ($tableCalls[0].summary.InnerText.Contains('"" (empty string)') -and !$tableCalls[0].summary.InnerText.Contains('Incomplete') -and
        $tableCalls[0].a.href.TrimStart('#') -ceq $referenceDoc.SelectSingleNode('//details[@data-tag="function_definition"]').id) 'Typed empty string and resolved local call'
    Assert-Review ($referenceDoc.SelectSingleNode('//span[@data-kind="Declaration"]').InnerText.Contains('"" (empty string)')) 'Empty declaration'
    Assert-Review ($tableCalls[1].summary.InnerText -match 'Incomplete.*unresolved symbol.*Missing or multiple operands') 'Missing arguments treated as empty literals'
    $library = Join-Path $PSScriptRoot 'fixtures\library'
    $caller = Join-Path $library 'caller.vtt'
    [xml]$alone = Read-Review $caller
    Assert-Review ($alone.SelectNodes('//summary[contains(., "matching export")]').Count -eq 0) 'Unexpected directory lookup'
    $overload = $alone.SelectSingleNode('//details[@data-tag="ttfunction"]/a')
    Assert-Review ($overload.href.TrimStart('#') -ceq $alone.SelectNodes('//details[@data-tag="function_definition"]')[1].id) 'Wrong local overload'
    dotnet $cli render $caller $out --case 'Check function scope' --library $library
    Assert-Review ($LASTEXITCODE -eq 0) 'Library lookup failed'
    [xml]$linked = [IO.File]::ReadAllText($out)
    $resolution = $linked.SelectNodes('//details[@data-tag="ttfunction"]/summary').InnerText
    Assert-Review ($resolution[1] -match 'matching export.*nested.*shared.vtt' -and !$resolution[1].Contains($library)) 'Missing relative export'
    Assert-Review ($resolution[2] -match 'ambiguous exported signature.*2 definitions.*nested.*shared.vtt.*second.vtt' -and !$resolution[2].Contains($library)) 'Duplicate export candidates'
    Assert-Review ($resolution[3].Contains('unresolved call') -and $resolution[4].Contains('unresolved call')) 'Private or disabled export'
    Assert-Review ($resolution[5].Contains('exported signature mismatch')) 'Mismatched export'
    Assert-Review ($resolution[6].Contains('external reference') -and $resolution[7].Contains('inactive')) 'Unsafe fallback'
    dotnet $cli render $caller $out --library $library
    Assert-Review ($LASTEXITCODE -eq 0) 'Library report failed'
    [xml]$linked = [IO.File]::ReadAllText($out)
    Assert-Review ($linked.SelectSingleNode('//details[@data-tag="tttestcase"]/summary').InnerText.Contains('matching export')) 'Case export lookup'
    dotnet $cli render $caller $out --library (Join-Path $library 'second.vtt')
    Assert-Review ($LASTEXITCODE -eq 0) 'Single-file library lookup failed'
    [xml]$scoped = [IO.File]::ReadAllText($out)
    $selected = $scoped.SelectNodes('//details[@data-tag="ttfunction"]/summary').InnerText
    Assert-Review ($selected[2] -match 'Duplicate.*matching export · second.vtt' -and !$selected[2].Contains($library)) 'Single-file selection'
    Assert-Review ($selected[1].Contains('unresolved call') -and $selected[0].Contains('local name and parameter types match')) 'Single-file lookup leaked to siblings or displaced locals'
    dotnet $cli render $caller $out --library $out 2>$null
    Assert-Review ($LASTEXITCODE -eq 1) 'Accepted non-VTT library file'
    $callFile = Join-Path $PSScriptRoot 'fixtures\calls.vtt'
    [xml]$caseDoc = Read-Review $callFile
    $refs = $caseDoc.SelectNodes('//details[@data-tag="tttestcase"]')
    Assert-Review ($refs[0].summary.InnerText.Contains('Case ID call-1')) 'Invocation ID'
    Assert-Review ($refs[1].summary.InnerText.Contains('ambiguous local name')) 'Ambiguous case'
    Assert-Review ($refs[3].summary.InnerText.Contains('conflicting case ID')) 'ID collision'
    Assert-Review ($refs[4].summary.InnerText.Contains('external reference')) 'External reference'
    Assert-Review ($caseDoc.SelectNodes('//details[@data-tag="tttestcase"]/a').Count -eq 2) 'False case link'
    $destination = $refs[2].a.href.TrimStart('#')
    Assert-Review ($caseDoc.SelectNodes('//details[@data-tag="tc_definition"]')[1].id -ceq $destination) 'Wrong definition for matching ID'
    Assert-Review ($caseDoc.SelectNodes('//details[@data-tag="tttestsequence"]/a').Count -eq 1) 'Sequence link'
    Assert-Review ($caseDoc.SelectSingleNode('//details[@data-tag="tttestcaselist"]/summary').InnerText.Contains('9 · 0')) 'List order'
    $list = $caseDoc.SelectSingleNode('//details[@data-tag="nettestcaselist"]/summary').InnerText
    Assert-Review ($list -match 'Offsets.*min -2 · max 6 · increment 2.*Offset \(list member\)') 'Range or list member'
    Assert-Review ($caseDoc.SelectNodes('//summary[span[@class="external"] and not(span[@class="warn"])]').Count -eq 3) 'External case warnings'
    dotnet $cli render $callFile $out --case 'First sample'
    Assert-Review ($LASTEXITCODE -eq 0) 'Case reference filter failed'
    [xml]$callOnly = [IO.File]::ReadAllText($out)
    Assert-Review ($callOnly.SelectNodes('//details[@data-tag="tttestcase"]').Count -eq 1 -and $callOnly.SelectNodes('//details/a').Count -eq 0) 'Dangling definition link'

    [xml]$messages = Read-Review (Join-Path $PSScriptRoot 'fixtures\diagnostics.vtt')
    $services = $messages.SelectNodes('//details[@data-tag="diagservice"]/summary')
    Assert-Review ($services.Count -eq 3) 'Lost diagnostic services'
    $fields = $services[0].SelectNodes('span[@data-kind]').InnerText
    Assert-Review (($fields[0..4] -join '|') -ceq 'Service Bench / Gauge / ReadChannel / Read (short path)|Timeout 1.25 s|P2 24 ms|P2 extended 0.4 s|Sending mode Demo mode') 'Diagnostic options or timing'
    Assert-Review (($fields[5..7] -join '|') -ceq 'Request bytes Channel : 00 0A|Request physical Offset : -2|Response Reply') 'Request fields'
    Assert-Review ($fields[8] -ceq 'Response physical Bench / Gauge / ReadChannel / Reply / Value / Scaled (short path) <= 8.00') 'Diagnostic comparison'
    Assert-Review ($fields[9] -ceq 'Response physical Mode == Ready (value table)') 'Diagnostic value table'
    Assert-Review ($fields[10] -ceq 'Copy response $reading (declared in Test case) ← Value') 'Diagnostic copy direction'
    Assert-Review ($services[1].InnerText.Contains('Response No fields specified')) 'Empty response'
    Assert-Review ($services[1].InnerText.Contains('response timeout 60000 ms (default)') -and !$services[0].InnerText.Contains('default')) 'Diagnostic timeout default'
    Assert-Review ($services[2].InnerText -match 'Incomplete.*unrecognized diagnostic path.*Unsupported future') 'Unsupported diagnostic'
    Assert-Review ($messages.SelectSingleNode('//details[@data-tag="comment"]/summary').InnerText.Contains('Keep <limits> & readings separate')) 'Comment'
    $reports = $messages.SelectNodes('//details[@data-tag="report"]/summary')
    Assert-Review ($reports[0].InnerText -match 'Gauge <sample> = %d & %d.*Object 1.*reading.*Object 2 Signal Rig::Count') 'Report text or object order'
    Assert-Review ($reports[1].InnerText -match 'Incomplete.*unresolved variable') 'Unknown report variable'
    $code = $messages.SelectSingleNode('//details[@data-tag="caplinline" and @data-status="Inactive"]/summary/span[@data-kind="Code"]')
    Assert-Review ($code.InnerText.Contains("`n  write(") -and $code.InnerText.Contains('</summary><script>unsafe()</script>')) 'CAPL literal or indentation'
    Assert-Review ($messages.SelectNodes('//script').Count -eq 0) 'CAPL markup escaped incorrectly'

    [xml]$operations = Read-Review (Join-Path $PSScriptRoot 'fixtures\operations.vtt')
    $calls = $operations.SelectNodes('//details[@data-tag="ttfunction"]/summary')
    Assert-Review ($calls[0].InnerText.Contains('local name and parameter types match')) 'Local function lookup'
    Assert-Review ($calls[1].InnerText.Contains('ambiguous local name')) 'Duplicate definition'
    Assert-Review ($calls[2].InnerText.Contains('local signature mismatch')) 'Mismatched parameters'
    Assert-Review ($calls[3].InnerText.Contains('unresolved call')) 'Missing definition'
    $external = $operations.SelectNodes('//summary[span[@class="external"]]')
    Assert-Review ($external.Count -eq 6) 'External classification'
    Assert-Review ($external[0].InnerText.Contains('Notebook.Record · Example')) 'Class and assembly'
    foreach ($index in 0,2,3) {
        Assert-Review ($null -eq $external[$index].SelectSingleNode('span[@class="warn"]')) 'False external warning'
    }
    foreach ($index in 1,4,5) {
        Assert-Review ($null -ne $external[$index].SelectSingleNode('span[@class="warn"]')) 'Missing external warning'
    }
    $argsText = $operations.SelectNodes('//details[@data-tag="netfunction"]//span[@data-kind="Argument"]').InnerText
    Assert-Review (($argsText -join '|') -ceq 'Arg 1 (string) <label>|Arg 2 (int) 0') 'Typed call arguments'
    Assert-Review ($operations.SelectSingleNode('//span[@data-kind="Return"]').InnerText.Contains('$unknownReading (unresolved variable)')) 'CAPL return'
    $comparisons = $operations.SelectNodes('//span[@data-kind="Comparison"]').InnerText
    Assert-Review (($comparisons[0..3] -join '|') -ceq 'Expect Signal Lab::Dial >= -2.50|Expect Signal Lab::Dial < 0|Expect 2 ? Unsupported future_operator|Match Signal Lab::Dial != 4') 'Comparison order or operator'
    $compound = @(
        'Expect 4 in inclusive range from limit < 3 ? 0 : 1 (expression · not evaluated) · to 7.50',
        'Expect 12 inclusive absolute tolerance base 10 · down 0 · up 2',
        'Expect 15 inclusive relative tolerance (fractions) base 16 · down 0.10 · up 0.25',
        'Expect 0 one of 0 · Idle & ready (value table)',
        'Expect 2 ? Unsupported range layout',
        'Expect 2 one of $missing (unresolved variable)'
    )
    Assert-Review (($comparisons[4..9] -join '|') -ceq ($compound -join '|')) 'Compound comparison fallback or precision'
    Assert-Review ($operations.SelectNodes('//span[@data-kind="Comparison"]/span[@class="issue"]').Count -eq 3) 'Lost comparison warnings'
    $options = $operations.SelectNodes('//span[@data-kind="Option"]').InnerText
    Assert-Review (($options -join '|') -ceq 'Join AND|Wait for signal updates (bus only) true') 'Await options'
    [xml]$semantics = Read-Review (Join-Path $PSScriptRoot 'fixtures\semantics.vtt')
    $breakFlags = $semantics.SelectNodes('//details[@data-tag="tc"]/summary/span').InnerText
    Assert-Review (($breakFlags -join '|') -ceq 'Break on Fail on|Break on Fail off|Break on Fail unknown') 'Break on Fail flags'
    $change = $semantics.SelectSingleNode('//details[@data-tag="statechange"]/summary')
    Assert-Review ($change.InnerText -match 'Wait 15 ms \(default\).*Expect .* > 4.*restore previous inputs and wait 0 ms \(default\)') 'Reset follows evaluation'
    $awaits = $semantics.SelectNodes('//details[@data-tag="awaitvaluematch"]/summary')
    Assert-Review ($awaits[0].InnerText -match 'all conditions at once.*no effect on SysVars.*0.00 ms \(default\) \(no time limit\)') 'Await defaults and ineffective update'
    Assert-Review ($awaits[1].InnerText -match '32 ms \(default\).*Join any' -and !$awaits[1].SelectSingleNode('span[@class="warn"]')) 'Mixed signal update or explicit join'
    Assert-Review ($awaits[2].InnerText.Contains('requires exactly one timeout')) 'Missing mandatory timeout'
    $available = $semantics.SelectSingleNode('//details[@data-tag="awaitsignalsavailable"]/summary')
    Assert-Review ($available.InnerText -match 'since measurement start.*0 s \(no time limit\)') 'Signal availability semantics'
    $waits = $semantics.SelectNodes('//details[@data-tag="wait"]/summary')
    Assert-Review ($waits[0].SelectSingleNode('span').InnerText -ceq '0 ms (default)') 'Fixed zero wait is finite'
    Assert-Review ($waits[1].InnerText.Contains('Incomplete') -and $waits[2].InnerText.Contains('Incomplete')) 'Malformed units received defaults'
    Assert-Review ($semantics.SelectNodes('//details[@data-tag="occurrence_count" and @class="warning-path"]/summary[contains(., "minimum occurrence count requires a timeout")]').Count -eq 1) 'Minimum without timeout'
    Assert-Review ($semantics.SelectNodes('//main//details[@data-tag="tc" and @class="warning-path"]').Count -eq 2) 'Review warning ancestors'
    [xml]$demo = Read-Review (Join-Path $PSScriptRoot '..\examples\demo_generic_automotive.vtt')
    $transition = $demo.SelectNodes('(//details[@data-tag="statechange"])[1]/summary/span[@data-kind]')
    Assert-Review (($transition.InnerText -join '|') -ceq 'SysVar Bench::Supply::Setpoint_V ← 13.5|Wait 350 ms|Expect SysVar Bench::Supply::Measured_V >= 13.2|Expect SysVar Bench::Supply::Measured_V <= 13.8') 'Supply stabilization order'
    $hil = $demo.SelectSingleNode('//details[@data-tag="tt"]/details[@data-tag="tf"]')
    $hilCases = $hil.SelectNodes('details[@data-tag="tf"]/details[@data-tag="tc"]')
    Assert-Review ($hilCases.Count -eq 4) 'Expected four HIL cases'
    $brake = $hilCases[0].SelectNodes('details[@data-tag="awaitvaluematch"]/summary/span[@data-kind]')
    Assert-Review (($brake.InnerText -join '|') -ceq 'Timeout 200 ms|Match SysVar Bench::AnalogIn::StopLamp_V > 10') 'Brake voltage deadline'
    $restore = @(
        'Bench::DigitalOut::BrakeSwitch ← 0'
        'BodyCAN::AccessInputs::DriverDoorOpen ← 0'
        'Bench::Supply::Setpoint_V ← 13.5'
        'BodyCAN::LightingRequest::StatusRequested ← 0'
    )
    for ($i = 0; $i -lt $hilCases.Count; $i++) {
        $cleanup = $hilCases[$i].SelectSingleNode('details[@data-tag="completion"]/details[@data-tag="set"]/summary/span[@data-kind="Assignment"]')
        Assert-Review ($cleanup.InnerText -ceq "SysVar $($restore[$i])") "Missing HIL case restoration $i"
    }
    $feedback = $hilCases[3].SelectNodes('details[@data-tag="awaitvaluematch"]/summary/span[@data-kind]')
    Assert-Review (($feedback.InnerText -join '|') -ceq 'Timeout 500 ms|Wait for signal updates (bus only) true|Match Signal BodyCAN::LightingResponse::StatusValid == 1') 'Updated DUT bus signal'
    Assert-Review ($hilCases[3].SelectNodes('details[@data-tag="preparation"]/details[@data-tag="awaitsignalsavailable"]').Count -eq 1) 'Check signal availability in preparation'
    $ineffective = $demo.SelectNodes('//details[@data-tag="awaitvaluematch"]/summary[contains(., "Match SysVar") and contains(., "Wait for signal updates (bus only) true")]')
    Assert-Review ($ineffective.Count -eq 0) 'Demo relies on signal updates for a SysVar'
    $shutdown = $hil.SelectNodes('details[@data-tag="completion"]//span[@data-kind="Assignment"]')
    Assert-Review (($shutdown.InnerText -join '|') -ceq 'SysVar Bench::DigitalOut::Ignition ← 0|SysVar Bench::Supply::Setpoint_V ← 0') 'HIL fixture shutdown'
    Assert-Review ($demo.SelectNodes('//summary/span[@class="warn"]').Count -eq 0) 'Uninterpreted demo step'

    $ns = 'http://www.vector-informatik.de/ITE/TestTable/1.0'
    dotnet $cli render $fixture $out --case ' child '
    Assert-Review ($LASTEXITCODE -eq 0) 'Case filter failed'
    [xml]$focused = [IO.File]::ReadAllText($out)
    Assert-Review ($focused.SelectNodes('//details[@data-tag="tc"]').Count -eq 1) 'Unrelated case in filter'
    Assert-Review ($focused.SelectNodes('//details[@data-tag="tf" and @data-status="Inactive"]//details[@data-tag="tc" and @data-status="Inherited"]').Count -eq 1) 'Filtered ancestry'
    $duplicate = "<tt xmlns='$ns'><tf><title>A</title><tf><title>A</title><tc><title>One</title></tc></tf></tf><tf><title>a</title><tc><title>Two</title></tc></tf><tf><title>AA</title></tf></tt>"
    [IO.File]::WriteAllText($inputFile, $duplicate)
    dotnet $cli render $inputFile $out --fixture A
    Assert-Review ($LASTEXITCODE -eq 0) 'Fixture filter failed'
    $prior = [IO.File]::ReadAllText($out)
    [xml]$focused = $prior
    Assert-Review ($focused.SelectNodes('//details[@data-tag="tf"]').Count -eq 3) 'Overlapping fixture filters'
    Assert-Review (($focused.SelectNodes('//details[@data-tag="tc"]/summary').InnerText -join '|') -ceq 'Test case One|Test case Two') 'Duplicate match order'
    dotnet $cli render $inputFile $out --fixture Absent 2>$null
    Assert-Review ($LASTEXITCODE -eq 1 -and [IO.File]::ReadAllText($out) -ceq $prior) 'Missing match replaced report'
    $many = '<comment><title>Repeated</title></comment>' * 1000
    [IO.File]::WriteAllText($inputFile, "<tt xmlns='$ns'><tc><title>Long</title>$many<future/></tc></tt>")
    [xml]$large = Read-Review $inputFile
    Assert-Review ($large.SelectNodes('//details[@data-tag="tc" and not(@open)]/summary[contains(., "Warnings inside")]').Count -eq 1) 'Folded warning'
    Assert-Review ($large.SelectNodes('//details[@data-tag="comment"]/pre').Count -eq 1000) 'Large report lost XML'
    [IO.File]::WriteAllText($inputFile, "<tt xmlns='$ns'/>")
    $empty = Read-Review $inputFile
    Assert-Review ($empty.Contains('No reviewable entries')) 'Unexplained empty report'
    foreach ($invalid in @('<tt/>', '<broken', "<!DOCTYPE tt><tt xmlns='$ns'/>", ("<tt xmlns='$ns'>" + '<x>'*130 + '</x>'*130 + '</tt>'))) {
        [IO.File]::WriteAllText($inputFile, $invalid)
        dotnet $cli render $inputFile $out 2>$null
        Assert-Review ($LASTEXITCODE -eq 1) 'Expected rejection'
        Assert-Review ([IO.File]::ReadAllText($out) -ceq $empty) 'Damaged prior report'
    }
    dotnet $cli validate $work 2>$null | Out-Null
    Assert-Review ($LASTEXITCODE -eq 1) 'Batch ignored invalid input'
    dotnet $cli validate (Join-Path $PSScriptRoot 'fixtures')
    Assert-Review ($LASTEXITCODE -eq 0) 'Fixture batch failed'
    Write-Host 'Structural checks passed'
} finally {
    $work.Delete($true)
}

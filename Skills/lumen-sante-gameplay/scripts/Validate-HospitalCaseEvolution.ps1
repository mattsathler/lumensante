#Requires -Version 5.1
[CmdletBinding()]
param([string]$AssemblyPath = (Join-Path $PSScriptRoot '../../../lumen-sante/bin/Debug/lumen-sante.dll'))

$ErrorActionPreference = 'Stop'
$sdkPath = Join-Path $PSScriptRoot '../../../Dependencies/RagePluginHookSDK.dll'
if (Test-Path -LiteralPath $sdkPath) { [void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $sdkPath).Path) }
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$evolution = $assembly.GetType('lumen_sante.Gameplay.HospitalCaseEvolution', $true)
$stateType = $evolution.GetNestedType('State', [Reflection.BindingFlags]'Public,NonPublic')
$advance = $evolution.GetMethod('Advance', $static)
$createRandom = $evolution.GetMethod('CreateRandom', $static)
$captureRandom = $evolution.GetMethod('RandomState', $static)
$catalog = $assembly.GetType('lumen_sante.Clinical.DiseaseCatalog', $true)
$diseases = $catalog.GetProperty('All', $static).GetValue($null)
$snapshotType = $assembly.GetType('lumen_sante.Clinical.ExamOrders+Snapshot', $true)
$medicationType = $assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedMedication', $true)
$parameterType = $assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedParameter', $true)

function New-CaseState($disease, [int]$risk, [long]$seed, [long]$origin, [string]$treatment = $null, $medications = $null) {
    $disease = $disease.PSObject.BaseObject
    $orders = [Activator]::CreateInstance($snapshotType)
    $orders.Id = [Guid]::NewGuid(); $orders.Name = 'Validação clínica'; $orders.Disease = $disease.GetType().GetProperty('Id', $instance).GetValue($disease)
    $orders.Room = 'Leito de validação'; $orders.Inpatient = $true
    $orders.Visits = 1; $orders.PriorExams = [string[]]@(); $orders.PriorExamMonths = [int[]]@()
    $orders.Symptoms = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedAnswer'), 0)
    $orders.Answers = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedAnswer'), 0)
    $orders.Care = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedCare'), 0)
    $orders.Exams = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedExam'), 0)
    $orders.Orders = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedExamOrder'), 0)
    if ($null -eq $medications) { $medications = [Array]::CreateInstance($medicationType, 0) }
    $orders.Medications = $medications
    $orders.Chemistry = [Array]::CreateInstance($parameterType, 0)
    $orders.Treatment = $treatment
    $orders.Recovered = ($risk -eq 0)
    $state = [Activator]::CreateInstance($stateType, $true)
    $stateType.GetProperty('Orders', $instance).SetValue($state, $orders)
    $stateType.GetProperty('Risk', $instance).SetValue($state, $risk)
    $stateType.GetProperty('NextSeverityTicks', $instance).SetValue($state, $(if ($risk -eq 0) { [long]0 } else { $origin + 1 }))
    $nextVitals = [Math]::Min([DateTime]::MaxValue.Ticks, $origin + 120L * [TimeSpan]::TicksPerSecond)
    $stateType.GetProperty('NextVitalsTicks', $instance).SetValue($state, $nextVitals)
    $stateType.GetProperty('ProcessedThroughTicks', $instance).SetValue($state, $origin)
    $stateType.GetProperty('RandomState', $instance).SetValue($state, $seed)
    return $state
}

function Invoke-Advance($state, $date, $disease) {
    $stateObject = $state.PSObject.BaseObject
    $diseaseObject = $disease.PSObject.BaseObject
    try { return $advance.Invoke($null, [object[]]@($stateObject, $date, $diseaseObject)).PSObject.BaseObject }
    catch { throw $_.Exception.InnerException }
}

$randomA = $createRandom.Invoke($null, [object[]]@([long]7234567)).PSObject.BaseObject
$null = $randomA.NextDouble()
$savedRandom = $captureRandom.Invoke($null, [object[]]@($randomA))
$randomB = $createRandom.Invoke($null, [object[]]@($savedRandom)).PSObject.BaseObject
if ($randomA.NextDouble() -ne $randomB.NextDouble()) { throw 'Roundtrip do RNG não reproduziu a sequência.' }

$base = [DateTime]::new(2026, 1, 1).Ticks
$through = [DateTime]::new(2026, 1, 1).AddSeconds(30).Ticks
$simple = $diseases | Where-Object { $_.GetType().GetProperty('NaturalRecoveryIntervals', $instance).GetValue($_) -gt 0 } | Select-Object -First 1
if ($null -eq $simple) { throw 'O catálogo não contém caso com recuperação natural para validar.' }
$first = Invoke-Advance (New-CaseState $simple 1 73421 $base) ([DateTime]::new($through)) $simple
$ordersProperty = $stateType.GetProperty('Orders', $instance)
if ($ordersProperty.GetValue($first).Room -ne 'Leito de validação' -or !$ordersProperty.GetValue($first).Inpatient) {
    throw 'Cópia clínica perdeu a unidade/leito do prontuário.'
}
$stateProperty = $stateType.GetProperty('ProcessedThroughTicks', $instance)
$riskProperty = $stateType.GetProperty('Risk', $instance)
$deceasedProperty = $stateType.GetProperty('Deceased', $instance)
$rngProperty = $stateType.GetProperty('RandomState', $instance)
$same = Invoke-Advance $first ([DateTime]::new($through)) $simple
if ($stateProperty.GetValue($same) -ne $stateProperty.GetValue($first) -or $riskProperty.GetValue($same) -ne $riskProperty.GetValue($first) -or
    $rngProperty.GetValue($same) -ne $rngProperty.GetValue($first)) { throw 'Avanço repetido no mesmo instante não foi idempotente.' }
$backward = Invoke-Advance $first ([DateTime]::new($base)) $simple
if ($stateProperty.GetValue($backward) -ne $stateProperty.GetValue($first) -or $riskProperty.GetValue($backward) -ne $riskProperty.GetValue($first)) {
    throw 'Relógio retrocedido alterou watermark ou risco.'
}
$longThrough = [DateTime]::new($base).AddMinutes(10)
$longInput = New-CaseState $simple 1 98231 $base
$longInputRandom = $rngProperty.GetValue($longInput)
$longJump = Invoke-Advance $longInput $longThrough $simple
$stepwise = New-CaseState $simple 1 98231 $base
for ($second = 1; $second -le 600; $second++) {
    $stepwise = Invoke-Advance $stepwise ([DateTime]::new($base).AddSeconds($second)) $simple
}
$longOrders = $ordersProperty.GetValue($longJump); $stepOrders = $ordersProperty.GetValue($stepwise)
$clinicalLong = ConvertTo-Json -Compress -Depth 8 -InputObject @($longOrders.Vitals, $longOrders.Leukocytes, $longOrders.Chemistry,
    $longOrders.Pain, $longOrders.Nausea, $longOrders.NasalCongestion, $longOrders.NaturalRecoveryProgress)
$clinicalStep = ConvertTo-Json -Compress -Depth 8 -InputObject @($stepOrders.Vitals, $stepOrders.Leukocytes, $stepOrders.Chemistry,
    $stepOrders.Pain, $stepOrders.Nausea, $stepOrders.NasalCongestion, $stepOrders.NaturalRecoveryProgress)
if ($riskProperty.GetValue($longJump) -ne $riskProperty.GetValue($stepwise) -or
    $rngProperty.GetValue($longJump) -ne $rngProperty.GetValue($stepwise) -or
    $stateType.GetProperty('NextSeverityTicks', $instance).GetValue($longJump) -ne $stateType.GetProperty('NextSeverityTicks', $instance).GetValue($stepwise) -or
    $stateType.GetProperty('NextVitalsTicks', $instance).GetValue($longJump) -ne $stateType.GetProperty('NextVitalsTicks', $instance).GetValue($stepwise) -or
    $clinicalLong -ne $clinicalStep) {
    throw 'Salto temporal grande divergiu do avanço em etapas.'
}
if ($rngProperty.GetValue($longInput) -ne $longInputRandom -or $stateProperty.GetValue($longInput) -ne $base) {
    throw 'Avanço modificou o estado de entrada em vez de devolver cópia.'
}

$batchThrough = [DateTime]::new($base).AddDays(10)
$bulk = New-CaseState $simple 0 98233 $base
$bulk = Invoke-Advance $bulk $batchThrough $simple
if ($stateProperty.GetValue($bulk) -ge $batchThrough.Ticks) { throw 'Salto longo não foi dividido em lotes.' }
$batchCount = 1
while ($stateProperty.GetValue($bulk) -lt $batchThrough.Ticks -and $batchCount -lt 5) {
    $bulk = Invoke-Advance $bulk $batchThrough $simple
    $batchCount++
}
if ($stateProperty.GetValue($bulk) -ne $batchThrough.Ticks) { throw 'Lotes não concluíram o período solicitado.' }
$daily = New-CaseState $simple 0 98233 $base
for ($day = 1; $day -le 10; $day++) {
    $daily = Invoke-Advance $daily ([DateTime]::new($base).AddDays($day)) $simple
}
$bulkOrders = $ordersProperty.GetValue($bulk); $dailyOrders = $ordersProperty.GetValue($daily)
$bulkClinical = ConvertTo-Json -Compress -Depth 8 -InputObject @($bulkOrders.Vitals, $bulkOrders.Leukocytes, $bulkOrders.Chemistry,
    $bulkOrders.Pain, $bulkOrders.Nausea, $bulkOrders.NasalCongestion, $bulkOrders.NaturalRecoveryProgress)
$dailyClinical = ConvertTo-Json -Compress -Depth 8 -InputObject @($dailyOrders.Vitals, $dailyOrders.Leukocytes, $dailyOrders.Chemistry,
    $dailyOrders.Pain, $dailyOrders.Nausea, $dailyOrders.NasalCongestion, $dailyOrders.NaturalRecoveryProgress)
if ($riskProperty.GetValue($bulk) -ne $riskProperty.GetValue($daily) -or
    $rngProperty.GetValue($bulk) -ne $rngProperty.GetValue($daily) -or
    $stateType.GetProperty('NextVitalsTicks', $instance).GetValue($bulk) -ne $stateType.GetProperty('NextVitalsTicks', $instance).GetValue($daily) -or
    $bulkClinical -ne $dailyClinical) { throw 'Lotes cooperativos divergiram do avanço em etapas diárias.' }

$invalid = New-CaseState $simple 1 12345 $base
$stateType.GetProperty('Risk', $instance).SetValue($invalid, 99)
try { Invoke-Advance $invalid ([DateTime]::new($through)) $simple; throw 'Risco inválido foi aceito.' }
catch [ArgumentException] { }

$recoveryCase = $diseases | Where-Object { $_.GetType().GetProperty('RequiresSpecificTreatment', $instance).GetValue($_) } | Select-Object -First 1
$recovered = $false
if ($null -ne $recoveryCase) {
    $id = $recoveryCase.GetType().GetProperty('Id', $instance).GetValue($recoveryCase)
    foreach ($seed in 1..500) {
        $trial = Invoke-Advance (New-CaseState $recoveryCase 1 $seed $base $id) ([DateTime]::new($base + 1)) $recoveryCase
        if ($ordersProperty.GetValue($trial).Recovered) { $recovered = $true; break }
    }
}
if (!$recovered) { throw 'Não foi possível confirmar a transição para recuperação.' }

$painCase = $diseases | Where-Object { $_.GetType().GetProperty('SymptomIds', $instance).GetValue($_) -contains 'pain' } | Select-Object -First 1
if ($null -eq $painCase) { throw 'O catálogo não contém caso com dor para validar expiração.' }
$meds = [Array]::CreateInstance($medicationType, 1)
$expiredPainMedicine = [Activator]::CreateInstance($medicationType)
$expiredPainMedicine.Class = [Enum]::Parse($assembly.GetType('lumen_sante.Clinical.MedicationClass'), 'Analgesic')
$expiredPainMedicine.Expires = $base + 1
$meds.SetValue($expiredPainMedicine, 0)
$expiredState = New-CaseState $painCase 1 45678 $base $null $meds
$ordersProperty.GetValue($expiredState).Pain = 1
$withoutMedicine = New-CaseState $painCase 1 45678 $base
$ordersProperty.GetValue($withoutMedicine).Pain = 1
$expiredResult = Invoke-Advance $expiredState ([DateTime]::new($base + 1)) $painCase
$plainResult = Invoke-Advance $withoutMedicine ([DateTime]::new($base + 1)) $painCase
if ($ordersProperty.GetValue($expiredResult).Pain -ne $ordersProperty.GetValue($plainResult).Pain -or
    $ordersProperty.GetValue($expiredResult).Medications.Count -ne 1 -or
    $ordersProperty.GetValue($expiredResult).Medications[0].Expires -ne ($base + 1)) {
    throw 'Medicamento expirado no instante do evento alterou a resposta ou foi removido do prontuário.'
}
$activeMeds = [Array]::CreateInstance($medicationType, 1)
$activePainMedicine = [Activator]::CreateInstance($medicationType)
$activePainMedicine.Class = [Enum]::Parse($assembly.GetType('lumen_sante.Clinical.MedicationClass'), 'Analgesic')
$activePainMedicine.Expires = $base + 2
$activeMeds.SetValue($activePainMedicine, 0)
$activeState = New-CaseState $painCase 1 45678 $base $null $activeMeds
$ordersProperty.GetValue($activeState).Pain = 1
$activeResult = Invoke-Advance $activeState ([DateTime]::new($base + 1)) $painCase
if ($ordersProperty.GetValue($activeResult).Pain -eq $ordersProperty.GetValue($plainResult).Pain) {
    throw 'Medicamento não expirado não alterou a resposta sintomática.'
}

$deathCase = $diseases | Sort-Object { $_.GetType().GetProperty('WorseningRisk', $instance).GetValue($_) } -Descending | Select-Object -First 1
$stageCount = $deathCase.GetType().GetProperty('Stages', $instance).GetValue($deathCase).Count
$deathId = $deathCase.GetType().GetProperty('Id', $instance).GetValue($deathCase)
$worsening = $deathCase.GetType().GetProperty('WorseningRisk', $instance).GetValue($deathCase)
$died = $false
foreach ($seed in 1..500) {
    $trial = Invoke-Advance (New-CaseState $deathCase ($stageCount - 1) $seed $base) ([DateTime]::new($base + 1)) $deathCase
    if ($deceasedProperty.GetValue($trial)) { $died = $true; break }
}
if (!$died) { throw "Não foi possível confirmar morte em $deathId (risco=$worsening, estágio=$stageCount)." }

$overflow = New-CaseState $simple 1 64231 ([DateTime]::MaxValue.Ticks - 100)
$stateType.GetProperty('NextSeverityTicks', $instance).SetValue($overflow, [DateTime]::MaxValue.Ticks - 1)
$stateType.GetProperty('NextVitalsTicks', $instance).SetValue($overflow, [DateTime]::MaxValue.Ticks - 1)
$atEnd = Invoke-Advance $overflow ([DateTime]::MaxValue) $simple
$endAgain = Invoke-Advance $atEnd ([DateTime]::MaxValue) $simple
if ($stateProperty.GetValue($endAgain) -ne [DateTime]::MaxValue.Ticks -or
    $riskProperty.GetValue($endAgain) -ne $riskProperty.GetValue($atEnd)) { throw 'Saturação de relógio gerou loop ou regressão.' }

Write-Output 'HospitalCaseEvolution validado: contrato inválido, recuperação, morte, expiração, idempotência, saltos, cópia e saturação.'

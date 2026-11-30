#Requires -Version 5.1
[CmdletBinding()]
param([string]$AssemblyPath = (Join-Path $PSScriptRoot '../../../lumen-sante/bin/Debug/lumen-sante.dll'))

$ErrorActionPreference = 'Stop'
$sdkPath = Join-Path $PSScriptRoot '../../../Dependencies/RagePluginHookSDK.dll'
if (Test-Path -LiteralPath $sdkPath) { [void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $sdkPath).Path) }
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$binding = [Reflection.BindingFlags]'Static,NonPublic'
$store = $assembly.GetType('lumen_sante.Gameplay.HospitalCaseCheckpoint', $true)
$dataType = $store.GetNestedType('Data', [Reflection.BindingFlags]'Public,NonPublic')
$caseType = $store.GetNestedType('Case', [Reflection.BindingFlags]'Public,NonPublic')
$snapshotType = $assembly.GetType('lumen_sante.Clinical.ExamOrders+Snapshot', $true)
$valid = $store.GetMethod('Valid', $binding)
$save = $store.GetMethod('Save', $binding)
$load = $store.GetMethod('Load', $binding)
$pathFor = $store.GetMethod('PathFor', $binding)
$problems = [System.Collections.Generic.List[string]]::new()
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('LumenCaseCheckpoint-' + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($tempRoot) | Out-Null

function New-Snapshot {
    $value = [Activator]::CreateInstance($snapshotType)
    $value.Id = [Guid]::NewGuid(); $value.Name = 'Checkpoint fixture'; $value.Disease = 'flu-like'; $value.Visits = 1
    $value.PriorExams = [string[]]@(); $value.PriorExamMonths = [int[]]@()
    $value.Symptoms = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedAnswer'), 0)
    $value.Answers = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedAnswer'), 0)
    $value.Care = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedCare'), 0)
    $value.Exams = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedExam'), 0)
    $value.Orders = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedExamOrder'), 0)
    $value.Medications = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedMedication'), 0)
    $value.Chemistry = [Array]::CreateInstance($assembly.GetType('lumen_sante.Clinical.ExamOrders+SavedParameter'), 0)
    return $value
}

function New-Case {
    $value = [Activator]::CreateInstance($caseType)
    $value.Orders = New-Snapshot
    $value.Appearance = [int[]]::new(52)
    $value.Location = 1; $value.DiagnosticRoomIndex = 0; $value.InpatientRoomIndex = -1
    $value.Risk = 1; $value.RandomState = 112233; $value.ClinicalRandomState = 445566
    return $value
}

function New-Data([string]$hospitalId = 'central-los-santos', [int]$layout = 7) {
    $value = [Activator]::CreateInstance($dataType)
    $value.HospitalId = $hospitalId; $value.LayoutVersion = $layout
    $value.Generation = 12; $value.SavedAtTicks = [DateTime]::UtcNow.Ticks
    $value.Cases.Add((New-Case))
    return $value
}

function Invoke-Valid($value, [string]$hospitalId = 'central-los-santos', [int]$layout = 7) {
    return [bool]$valid.Invoke($null, [object[]]@($value.PSObject.BaseObject, [string]$hospitalId, [int]$layout))
}

function Invoke-Save([string]$path, $value) {
    $logger = [Action[string]]{ param($message) }
    return [bool]$save.Invoke($null, [object[]]@([string]$path, $value.PSObject.BaseObject, $logger))
}

function Invoke-Load([string]$path, [string]$hospitalId = 'central-los-santos', [int]$layout = 7) {
    $logger = [Action[string]]{ param($message) }
    return $load.Invoke($null, [object[]]@([string]$path, [string]$hospitalId, [int]$layout, $logger)).PSObject.BaseObject
}

function Expect-Invalid($value, [string]$name) {
    if (Invoke-Valid $value) { $problems.Add("Valid aceitou $name.") }
}

function Read-BytesSignature([string]$path) {
    return [Convert]::ToBase64String([IO.File]::ReadAllBytes($path))
}

try {
    $expectedPath = [IO.Path]::Combine($tempRoot, 'Hospitals', 'central-los-santos', 'cases.json')
    $actualPath = $pathFor.Invoke($null, [object[]]@([string]$tempRoot, [string]'central-los-santos'))
    if ($actualPath -ne $expectedPath) { $problems.Add('PathFor não gerou a árvore isolada esperada.') }

    $data = New-Data
    if (!(Invoke-Valid $data)) { throw 'Fixture de checkpoint deveria ser válida.' }
    if (!(Invoke-Save $actualPath $data)) { throw 'Save falhou no roundtrip inicial.' }
    $before = Read-BytesSignature $actualPath
    $loaded = Invoke-Load $actualPath
    if ($loaded.HospitalId -ne $data.HospitalId -or $loaded.LayoutVersion -ne $data.LayoutVersion -or
        $loaded.Generation -ne $data.Generation -or $loaded.Cases.Count -ne 1 -or
        $loaded.Cases[0].Orders.Id -ne $data.Cases[0].Orders.Id -or
        $loaded.Cases[0].RandomState -ne $data.Cases[0].RandomState -or
        ($loaded.Cases[0].Appearance -join ',') -ne ($data.Cases[0].Appearance -join ',')) {
        $problems.Add('Roundtrip não preservou os dados do checkpoint.')
    }

    if (Invoke-Valid $data 'st-fiacre' 7) { $problems.Add('Valid aceitou outro HospitalId.') }
    if (Invoke-Valid $data 'central-los-santos' 8) { $problems.Add('Valid aceitou outra versão de layout.') }
    foreach ($mismatch in @(@('st-fiacre', 7), @('central-los-santos', 8))) {
        $rejected = $false
        try { $null = Invoke-Load $actualPath $mismatch[0] $mismatch[1] }
        catch { $rejected = $true }
        if (!$rejected) { $problems.Add("Load aceitou destino incompatível ($($mismatch[0]), layout $($mismatch[1])).") }
    }
    if (!(Test-Path -LiteralPath $actualPath) -or $before -ne (Read-BytesSignature $actualPath)) {
        $problems.Add('Load com destino incompatível alterou o arquivo original.')
    }

    $invalid = New-Data; $invalid.Cases[0].Appearance = [int[]]::new(51)
    Expect-Invalid $invalid 'appearance com tamanho inválido'
    $invalid = New-Data; $invalid.Cases[0].Appearance[10] = 1001
    Expect-Invalid $invalid 'appearance fora do intervalo'
    $invalid = New-Data; $invalid.Cases[0].Appearance[10] = -2
    Expect-Invalid $invalid 'appearance abaixo do intervalo'
    $invalid = New-Data; $invalid.Cases[0].Risk = -1
    Expect-Invalid $invalid 'risco negativo'
    $invalid = New-Data; $invalid.Cases[0].Risk = 21
    Expect-Invalid $invalid 'risco acima do limite'
    $invalid = New-Data; $invalid.Cases[0].DiagnosticRoomIndex = -1
    Expect-Invalid $invalid 'índice de consultório negativo'
    $invalid = New-Data; $invalid.Cases[0].InpatientRoomIndex = -2
    Expect-Invalid $invalid 'índice de leito abaixo do limite'
    $invalid = New-Data; $invalid.SavedAtTicks = [DateTime]::MaxValue.Ticks + 1
    Expect-Invalid $invalid 'data posterior a DateTime.MaxValue'
    $invalid = New-Data; $invalid.Cases[0].ReturnAtTicks = [DateTime]::MaxValue.Ticks + 1
    Expect-Invalid $invalid 'data de retorno fora dos limites'
    $invalid = New-Data; $invalid.Cases[0].NextVitalsTicks = -1
    Expect-Invalid $invalid 'data de sinais vitais negativa'
    $duplicate = New-Data; $secondCase = New-Case; $secondCase.Orders.Id = $duplicate.Cases[0].Orders.Id; $duplicate.Cases.Add($secondCase)
    Expect-Invalid $duplicate 'ID de caso duplicado'

    foreach ($unsafeId in @('../outside', 'a/b', 'UpperCase', '.', '')) {
        $rejected = $false
        try { $null = $pathFor.Invoke($null, [object[]]@([string]$tempRoot, [string]$unsafeId)) }
        catch { $rejected = $true }
        if (!$rejected) { $problems.Add("PathFor aceitou ID inseguro: '$unsafeId'.") }
    }

    $badSave = New-Data; $badSave.Cases[0].Risk = 21
    if (Invoke-Save $actualPath $badSave) { $problems.Add('Save aceitou dados inválidos.') }
    if ($before -ne (Read-BytesSignature $actualPath)) {
        $problems.Add('Save inválido alterou bytes existentes.')
    }
    $duplicateSave = New-Data; $duplicateCase = New-Case; $duplicateCase.Orders.Id = $duplicateSave.Cases[0].Orders.Id
    $duplicateSave.Cases.Add($duplicateCase)
    if (Invoke-Save $actualPath $duplicateSave) { $problems.Add('Save aceitou IDs duplicados.') }
    if ($before -ne (Read-BytesSignature $actualPath)) {
        $problems.Add('Save de IDs duplicados alterou bytes existentes.')
    }

    $misdirectedPath = [IO.Path]::Combine($tempRoot, 'Hospitals', 'st-fiacre', 'cases.json')
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($misdirectedPath)) | Out-Null
    $misdirectedSentinel = [Text.Encoding]::UTF8.GetBytes('do-not-replace')
    [IO.File]::WriteAllBytes($misdirectedPath, $misdirectedSentinel)
    $misdirectedBefore = Read-BytesSignature $misdirectedPath
    if (Invoke-Save $misdirectedPath $data) {
        $problems.Add('Save aceitou gravar HospitalId central-los-santos no destino st-fiacre.')
        $wrongLoadRejected = $false
        try { $null = Invoke-Load $misdirectedPath 'st-fiacre' 7 }
        catch { $wrongLoadRejected = $true }
        if (!$wrongLoadRejected) { $problems.Add('Load no hospital de destino aceitou o checkpoint de outro hospital.') }
    }
    if ($misdirectedBefore -ne (Read-BytesSignature $misdirectedPath)) {
        $problems.Add('Save com destino incorreto alterou bytes preexistentes.')
    }

    $temporaryDirectory = $actualPath + '.tmp'
    [IO.Directory]::CreateDirectory($temporaryDirectory) | Out-Null
    $changed = New-Data; $changed.Generation++
    if (Invoke-Save $actualPath $changed) { $problems.Add('Save reportou sucesso com o arquivo temporário bloqueado.') }
    if ($before -ne (Read-BytesSignature $actualPath)) {
        $problems.Add('Falha de Save substituiu os bytes anteriores.')
    }
    [IO.Directory]::Delete($temporaryDirectory)

    $corrupt = [IO.Path]::Combine($tempRoot, 'corrupt.json')
    $corruptBytes = [Text.Encoding]::UTF8.GetBytes('{"Version":1,"HospitalId":"central-los-santos","LayoutVersion":7,"Cases":null}')
    [IO.File]::WriteAllBytes($corrupt, $corruptBytes)
    $corruptRejected = $false
    try { $null = Invoke-Load $corrupt }
    catch { $corruptRejected = $true }
    if (!$corruptRejected -or [Convert]::ToBase64String($corruptBytes) -ne (Read-BytesSignature $corrupt)) {
        $problems.Add('Load não rejeitou/preservou o arquivo corrompido.')
    }

    if ($problems.Count -gt 0) { throw ($problems -join [Environment]::NewLine) }
    Write-Output 'HospitalCaseCheckpoint validado: roundtrip, isolamento, limites, duplicatas, atomicidade, falha de gravação e traversal.'
}
finally {
    if (Test-Path -LiteralPath $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force }
}

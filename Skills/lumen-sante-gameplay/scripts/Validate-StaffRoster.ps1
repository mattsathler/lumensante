#Requires -Version 5.1
param([string]$AssemblyPath = 'lumen-sante/bin/Debug/lumen-sante.dll')

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $repositoryRoot 'Dependencies/RagePluginHookSDK.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags = [Reflection.BindingFlags]'NonPublic, Public, Static, Instance'
$rosterType = $assembly.GetType('lumen_sante.Gameplay.StaffRoster', $true)
$memberType = $rosterType.GetNestedType('Member', [Reflection.BindingFlags]'NonPublic, Public')
$intervalType = $rosterType.GetNestedType('Interval', [Reflection.BindingFlags]'NonPublic, Public')
$dataType = $rosterType.GetNestedType('Data', [Reflection.BindingFlags]'NonPublic, Public')
$uniformType = $rosterType.GetNestedType('UniformDefinition', [Reflection.BindingFlags]'NonPublic, Public')
$faceType = $assembly.GetType('lumen_sante.Gameplay.DoctorProfiles+Appearance', $true)
$outfitType = $assembly.GetType('lumen_sante.Gameplay.DoctorProfiles+Outfit', $true)
$valid = $rosterType.GetMethod('Valid', $flags)
$scheduled = $rosterType.GetMethod('IsScheduled', $flags)
$handoverWindow = $rosterType.GetMethod('IsHandoverWindow', $flags)
$commit = $rosterType.GetMethod('Commit', $flags)

function Set-Property($target, [string]$name, $value) {
    $target.GetType().GetProperty($name, $flags).SetValue($target, $value)
}

function New-Roster {
    $data = [Activator]::CreateInstance($dataType, $true)
    $memberListType = [System.Collections.Generic.List``1].MakeGenericType($memberType)
    $intervalListType = [System.Collections.Generic.List``1].MakeGenericType($intervalType)
    $uniformListType = [System.Collections.Generic.List``1].MakeGenericType($uniformType)
    $staff = [Activator]::CreateInstance($memberListType)
    $uniforms = [Activator]::CreateInstance($uniformListType)
    foreach ($role in @('doctor', 'surgeon', 'nurse')) {
        foreach ($female in @($false, $true)) {
            $uniform = [Activator]::CreateInstance($uniformType, $true)
            Set-Property $uniform 'Role' $role
            Set-Property $uniform 'Female' $female
            Set-Property $uniform 'Outfit' ([Activator]::CreateInstance($outfitType))
            [void]$uniforms.Add($uniform)
        }
    }
    Set-Property $data 'Uniforms' $uniforms
    $id = 1
    foreach ($shift in 0..2) {
        foreach ($role in @('doctor', 'doctor', 'surgeon', 'nurse')) {
            $member = [Activator]::CreateInstance($memberType, $true)
            Set-Property $member 'Id' ([Guid]::NewGuid().ToString('N'))
            Set-Property $member 'Name' ('Staff ' + $id)
            Set-Property $member 'Female' ($id % 2 -eq 0)
            Set-Property $member 'Role' $role
            Set-Property $member 'Face' ([Activator]::CreateInstance($faceType))
            Set-Property $member 'Uniform' ([Activator]::CreateInstance($outfitType))
            $schedule = [Activator]::CreateInstance($intervalListType)
            foreach ($day in 0..6) {
                $interval = [Activator]::CreateInstance($intervalType, $true)
                Set-Property $interval 'StartMinute' ($day * 1440 + $shift * 480)
                Set-Property $interval 'DurationMinutes' 480
                [void]$schedule.Add($interval)
            }
            Set-Property $member 'Schedule' $schedule
            [void]$staff.Add($member)
            $id++
        }
    }
    Set-Property $data 'Staff' $staff
    return $data
}

function Assert($condition, [string]$message) { if (!$condition) { throw $message } }

$data = New-Roster
Assert ($valid.Invoke($null, @($data))) 'Generated weekly roster should provide valid coverage.'
$first = $data.Staff[0]
Assert ($scheduled.Invoke($null, @($first, [DateTime]::new(2024, 1, 1, 0, 0, 0)))) 'Monday shift start should be inclusive.'
Assert (!$scheduled.Invoke($null, @($first, [DateTime]::new(2024, 1, 1, 8, 0, 0)))) 'Monday shift end should be exclusive.'
Assert ($handoverWindow.Invoke($null, @($data.Staff[0], $data.Staff[4], [DateTime]::new(2024, 1, 1, 8, 5, 0)))) 'Consecutive doctors should have an optional handover window.'
Assert (!$handoverWindow.Invoke($null, @($data.Staff[0], $data.Staff[4], [DateTime]::new(2024, 1, 1, 8, 10, 0)))) 'Handover window should close after ten minutes.'
Assert (!$handoverWindow.Invoke($null, @($data.Staff[0], $data.Staff[7], [DateTime]::new(2024, 1, 1, 8, 5, 0)))) 'Handover must not pair different roles.'
Assert ($scheduled.Invoke($null, @($first, [DateTime]::new(2024, 1, 7, 7, 59, 0)))) 'Sunday shift should remain covered.'
Assert (!$scheduled.Invoke($null, @($first, [DateTime]::new(2024, 1, 7, 8, 0, 0)))) 'Sunday shift end should be exclusive.'

$data = New-Roster
foreach ($member in $data.Staff) {
    foreach ($interval in $member.Schedule) { $interval.StartMinute = ($interval.StartMinute + 60) % 10080 }
}
Assert ($valid.Invoke($null, @($data))) 'Coverage crossing the weekly boundary should be valid.'
$lastShift = $data.Staff[8]
Assert ($scheduled.Invoke($null, @($lastShift, [DateTime]::new(2024, 1, 8, 0, 59, 0)))) 'Sunday shift should continue into Monday.'
Assert (!$scheduled.Invoke($null, @($lastShift, [DateTime]::new(2024, 1, 8, 1, 0, 0)))) 'Wrapped shift end should be exclusive.'

$data = New-Roster
$data.Staff[3].Role = 'doctor'
Assert (!$valid.Invoke($null, @($data))) 'A shift without nursing coverage must be rejected.'
$data = New-Roster
$data.Staff[0].Id = $data.Staff[1].Id
Assert (!$valid.Invoke($null, @($data))) 'Duplicate staff IDs must be rejected.'

foreach ($property in @('Head', 'HeadTexture', 'Hair', 'HairTexture', 'HairColor', 'Highlights', 'Eyes')) {
    $data = New-Roster
    $face = $data.Staff[0].Face
    Set-Property $face $property 1001
    Assert (!$valid.Invoke($null, @($data))) ("Out-of-range face property {0} must be rejected." -f $property)
}
foreach ($property in @('HeadPalette', 'HairPalette')) {
    $data = New-Roster
    Set-Property $data.Staff[0].Face $property 4
    Assert (!$valid.Invoke($null, @($data))) ("Out-of-range face palette {0} must be rejected." -f $property)
}

# Existing zero hairstyles are repaired once without replacing custom choices.
$upgradeHair = $rosterType.GetMethod('UpgradeHair', $flags)
$data = New-Roster
Set-Property $data.Staff[0].Face 'Hair' 17
Assert ($upgradeHair.Invoke($null, @($data))) 'Legacy hair should migrate.'
Assert ($data.Staff[0].Face.Hair -eq 17) 'Existing nonzero hair should be preserved.'
Assert (@($data.Staff | Where-Object { $_.Face.Hair -eq 0 }).Count -eq 0) 'Migration should repair zero hairstyles.'
Assert ($valid.Invoke($null, @($data))) 'Hair migration should preserve a valid roster.'
Set-Property $data.Staff[1].Face 'Hair' 0
Assert (!$upgradeHair.Invoke($null, @($data))) 'Migration must not run twice.'
Assert ($data.Staff[1].Face.Hair -eq 0) 'Subsequent deliberate bald choices should remain unchanged.'

# Embedded defaults must match the four uniforms captured in game.
$defaultsPath = Join-Path $repositoryRoot 'lumen-sante/Data/StaffUniformDefaults.json'
$defaults = [IO.File]::ReadAllText($defaultsPath) | ConvertFrom-Json
Assert ($defaults.Count -eq 4) 'Expected doctor and nurse defaults for both sexes.'
$defaultUniform = $rosterType.GetMethod('DefaultUniform', $flags)
foreach ($definition in $defaults) {
    $outfit = $defaultUniform.Invoke($null, @([string]$definition.Role, [bool]$definition.Female))
    foreach ($property in 'Pieces','Textures','Palettes','Props','PropTextures') {
        Assert (($outfit.$property -join ',') -eq ($definition.Outfit.$property -join ',')) ("Embedded default differs: {0}/{1}/{2}" -f $definition.Role,$definition.Female,$property)
    }
}
# Generate invokes native appearance helpers; validate new generation in GTA V.

# A corrupt prior backup must be preserved while a valid roster is saved.
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('lumen-staff-roster-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($tempRoot)
try {
    $logger = [Action[string]] { param($message) }
    $constructor = $rosterType.GetConstructor($flags, $null, [Type[]]@([string], [Action[string]]), $null)
    $constructorArguments = [object[]]@([string]$tempRoot, [Action[string]]$logger)
    $roster = $constructor.Invoke($constructorArguments)
    $initial = New-Roster
    Assert ($commit.Invoke($roster, @($initial))) 'Initial roster should be written.'
    $staffPath = Join-Path $tempRoot 'staff.json'
    $backupPath = $staffPath + '.bak'
    [IO.File]::WriteAllText($backupPath, '{ truncated backup', [Text.Encoding]::UTF8)
    $replacement = New-Roster
    Assert ($commit.Invoke($roster, @($replacement))) 'Saving should succeed when the existing backup is malformed.'
    $preserved = [IO.Directory]::GetFiles($tempRoot, 'staff.json.bak.invalid-*')
    Assert ($preserved.Length -eq 1) 'Malformed backup should be moved to a uniquely named preserved file.'
    Assert ([IO.File]::ReadAllText($preserved[0]).Contains('truncated backup')) 'Preserved backup contents should remain unchanged.'
}
finally {
    [IO.Directory]::Delete($tempRoot, $true)
}

Write-Host 'Staff roster coverage, weekly boundaries, handover eligibility, nursing minimum, duplicate IDs, face bounds and backup preservation passed.'

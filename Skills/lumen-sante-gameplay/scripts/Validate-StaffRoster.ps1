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

Write-Host 'Staff roster coverage, weekly boundaries, handover eligibility, nursing minimum and duplicate IDs passed.'

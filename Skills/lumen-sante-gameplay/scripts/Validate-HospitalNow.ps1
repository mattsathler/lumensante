#Requires -Version 5.1
[CmdletBinding()]
param([string]$AssemblyPath = 'lumen-sante/bin/Debug/lumen-sante.dll')
$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $repository 'Dependencies/RagePluginHookSDK.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
Add-Type -AssemblyName System.Web.Extensions
$serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$type = $assembly.GetType('lumen_sante.Gameplay.HospitalNow', $true)
$rosterType = $assembly.GetType('lumen_sante.Gameplay.StaffRoster', $true)
$observationType = $type.GetNestedType('Observation', $flags)
$activityType = $type.GetNestedType('Activity', $flags)
$capture = $type.GetMethod('Capture', $flags)
$resolve = $type.GetMethod('ResolveTurn', $flags)
$areaForPlace = $type.GetMethod('AreaForPlace', $flags)
$roster = [Activator]::CreateInstance($rosterType.GetNestedType('Data', $flags), $true)
function Assert($condition, [string]$message) { if (!$condition) { throw $message } }
function Member([string]$id, [string]$role, [int]$start, [int]$duration) {
    $member = [Activator]::CreateInstance($rosterType.GetNestedType('Member', $flags), $true)
    $member.Id=$id; $member.Name='Staff '+$id; $member.Role=$role
    $interval = [Activator]::CreateInstance($rosterType.GetNestedType('Interval', $flags), $true)
    $interval.StartMinute=$start; $interval.DurationMinutes=$duration
    $member.Schedule.Add($interval)
    return $member
}
function Observe([string]$id, [bool]$present=$true, [bool]$reserved=$false) {
    $observed = [Activator]::CreateInstance($observationType, $true)
    $observed.Id=$id; $observed.Name=$id; $observed.Role='doctor'; $observed.Alive=$true
    $observed.Present=$present; $observed.Available=$present; $observed.Reserved=$reserved
    $observed.Description=if($reserved){'Unknown'}else{'Circulando'}
    return $observed
}
function Activity([string]$id, [string]$description) {
    $work=[Activator]::CreateInstance($activityType,$true)
    $work.StaffId=$id; $work.Description=$description; $work.Place='Room 3'; $work.Destination=$true
    return $work
}
function TypedArray($itemType, [object[]]$values) {
    $array=[Array]::CreateInstance($itemType,$values.Length)
    for($i=0;$i -lt $values.Length;$i++){ $array.SetValue($values[$i].PSObject.BaseObject,$i) }
    return ,$array
}
function Capture($data,[DateTime]$now,[object[]]$observed=@(),[object[]]$work=@()) {
    $inputData=if($null -eq $data){$null}else{$data.PSObject.BaseObject}
    $capture.Invoke($null,[object[]]@($inputData,$now,(TypedArray $observationType $observed),(TypedArray $activityType $work)))
}
function Turn($member,[DateTime]$now,[bool]$adjacent=$true) {
    $resolve.Invoke($null,[object[]]@($member.PSObject.BaseObject,$now,$adjacent))
}
$now=[DateTime]::new(2026,11,30,8,0,0) # Monday
$doctor=Member 'one' doctor 480 480
$nurse=Member 'two' nurse 480 480
$roster.Staff.Add($doctor);$roster.Staff.Add($nurse)
$absent=Capture $roster $now
Assert ($absent.Rows.Count -eq 2 -and $absent.Present -eq 0 -and $absent.Available -eq 0) 'Scheduled staff without actors must not appear present or available.'
Assert ($absent.Rows[0].Remaining -eq '08h00') 'Remaining shift time incorrect.'
$live=Observe 'npc-staff:one' $true $true
$work=Activity 'npc-staff:one' 'Consulting'
$before=$serializer.Serialize($roster.PSObject.BaseObject)+'|'+$serializer.Serialize($live.PSObject.BaseObject)+'|'+$serializer.Serialize($work.PSObject.BaseObject)
$snapshot=Capture $roster $now @($live,$live) @($work,(Activity 'npc-staff:one' 'Conflicting lower-priority activity'))
Assert ($snapshot.Rows.Count -eq 2 -and $snapshot.Present -eq 1 -and $snapshot.Busy -eq 1 -and $snapshot.Available -eq 0) 'Deduplication, task precedence or totals incorrect.'
$row=$snapshot.Rows | Where-Object Id -eq 'npc-staff:one'
Assert ($row.Description -eq 'Consulting' -and $row.Destination -and $row.Place -eq 'Room 3') 'Task description/destination lost.'
Assert ($row.Area -eq 'unknown') 'Unknown task room was assigned a sector.'
Assert ($areaForPlace.Invoke($null,[object[]]@('Sala Diagnóstico II')) -eq 'clinic') 'Diagnostic room was not classified as Clinic.'
Assert ($areaForPlace.Invoke($null,[object[]]@('Enfermaria VII')) -eq 'ward') 'Ward bed was not classified as Ward/Rooms.'
Assert ($areaForPlace.Invoke($null,[object[]]@('Quarto 2')) -eq 'ward') 'Inpatient room was not classified as Ward/Rooms.'
Assert ($areaForPlace.Invoke($null,[object[]]@('Recepção')) -eq 'support') 'Reception was not classified as support.'
Assert ($areaForPlace.Invoke($null,[object[]]@('Área futura')) -eq 'unknown') 'Unknown room was assigned an operational sector.'
$clinicWork=Activity 'npc-staff:one' 'Examining'; $clinicWork.Place='Sala Diagnóstico II'
$clinicRow=(Capture $roster $now @($live) @($clinicWork)).Rows | Where-Object Id -eq 'npc-staff:one'
Assert ($clinicRow.Area -eq 'clinic' -and $clinicRow.Destination) 'Active task did not publish its destination area.'
$after=$serializer.Serialize($roster.PSObject.BaseObject)+'|'+$serializer.Serialize($live.PSObject.BaseObject)+'|'+$serializer.Serialize($work.PSObject.BaseObject)
Assert ($before -eq $after) 'Observation modified source roster, staff or task.'
$live.Reserved=$false
$released=Capture $roster $now @($live) @($work)
$row=$released.Rows | Where-Object Id -eq 'npc-staff:one'
Assert (!$row.Busy -and $row.Available -and $row.Description -ne 'Consulting') 'Released task still shown as active.'
$live.Reserved=$true; $live.Retiring=$true
$ending=Capture $roster ($now.AddHours(8)) @($live) @($work)
Assert ($ending.Rows.Count -eq 1 -and $ending.Rows[0].RemainingMinutes -eq 0 -and $ending.Rows[0].Situation -eq 3 -and !$ending.Rows[0].Available) 'Ended shift must not show negative time or availability.'
$live.Leaving=$true;$live.Present=$false
$leaving=Capture $roster ($now.AddHours(8)) @($live) @($work)
Assert ($leaving.Rows[0].Situation -eq 4 -and $leaving.Busy -eq 0 -and $leaving.Present -eq 0) 'Leaving actor incorrectly counted inside.'
$next=Member 'three' nurse 960 480
$roster.Staff.Add($next)
$early=Observe 'npc-staff:three' $false;$early.Entering=$true
$earlySnapshot=Capture $roster ($now.AddHours(8).AddMinutes(-5)) @($early)
$row=$earlySnapshot.Rows | Where-Object Id -eq 'npc-staff:three'
Assert ($row.TurnStatus -eq 'Chegada antecipada' -and !$row.Scheduled -and !$row.Available) 'Early arrival counted as current shift.'
$start=Turn $next ($now.AddHours(8))
Assert ($start.Kind -eq 0 -and $start.Start -eq $now.AddHours(8)) 'Shift boundary not inclusive.'
$midnight=Member night doctor (6*1440+23*60) 120
$monday=[DateTime]::new(2026,12,7,0,30,0)
$cross=Turn $midnight $monday
Assert ($cross.Kind -eq 0 -and $cross.Start -eq $monday.Date.AddDays(-1).AddHours(23) -and $cross.End -eq $monday.Date.AddHours(1)) 'Sunday-to-Monday wrap lost shift occurrence.'
$year=Member year doctor (3*1440+23*60) 120 # Thursday 31 December 2026
$yearTurn=Turn $year ([DateTime]::new(2027,1,1,0,30,0))
Assert ($yearTurn.Kind -eq 0 -and $yearTurn.Start.Year -eq 2026 -and $yearTurn.End.Year -eq 2027) 'New-year shift failed.'
$rewind=Turn $doctor ($now.AddMinutes(-5))
Assert ($rewind.Kind -eq 1) 'Rewound clock reused an ended/current occurrence.'
$outgoing=Observe 'npc-staff:one' $false
$outgoing.Leaving=$true; $outgoing.Retiring=$true
$oldShift=Capture $roster ($now.AddDays(7).AddMinutes(-5)) @($outgoing)
$oldRow=$oldShift.Rows | Where-Object Id -eq 'npc-staff:one'
Assert ($oldRow.TurnStatus -eq 'Plantão encerrado') 'Outgoing actor was relabelled as an anticipated arrival.'
$session=Observe 'npc-session:one'
$fallback=Capture $null $now @($session)
Assert (!$fallback.RosterAvailable -and $fallback.Rows.Count -eq 1 -and $fallback.Rows[0].RemainingMinutes -eq -1) 'Session fallback invented a shift.'
$reception=Observe 'npc-session:reception-1'
$reception.Role='reception'; $reception.Available=$false
$receptionSnapshot=Capture $roster $now @($reception)
$receptionRow=$receptionSnapshot.Rows | Where-Object Id -eq 'npc-session:reception-1'
Assert ($receptionRow.RoleLabel -eq 'Recepção' -and $receptionRow.RemainingMinutes -eq -1 -and !$receptionRow.Available) 'Fixed receptionist was given an invented schedule or clinical availability.'
$invalidClock=Capture $roster ([DateTime]::MinValue) @($session)
Assert (!$invalidClock.ClockAvailable -and $invalidClock.Rows.Count -eq 1) 'Invalid clock invented scheduled presence.'
$unknown=Observe 'npc-staff:one' $true $true
$noTask=Capture $roster $now @($unknown)
Assert ($noTask.Busy -eq 0 -and $noTask.Available -eq 0) 'Reservation without an owner fabricated work or availability.'
$session.Alive=$false
$dead=Capture $null $now @($session) @($work)
Assert ($dead.Rows.Count -eq 0) 'Dead/stale actors remain listed as present.'
$earliest=Turn $doctor ([DateTime]::MinValue.AddMinutes(1))
$latest=Turn $doctor ([DateTime]::MaxValue)
Write-Output 'HospitalNow passed: weekly/day/year boundaries, ended/early shifts, absence, deduplication, activity precedence, release, fallback, invalid clock and immutable capture.'

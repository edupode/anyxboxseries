# Run after build.cmd with Windows PowerShell. Use synthetic records, never a real game slot.
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\JuliasTrainerModLoader.exe").Path)
$select = $assembly.GetType("XboxGameTrainer.SaveEditorForm").GetMethod("AddChoices", [Reflection.BindingFlags]'Static,NonPublic')
$progress = New-Object XboxGameTrainer.ProgressState
$section = New-Object XboxGameTrainer.ProgressCategory
foreach ($id in '00000001','00000002','00000003') {
    $section.Challenges.Add((New-Object XboxGameTrainer.ProgressChallenge -Property @{Id=$id; Done=$id -eq '00000003'}))
    $progress.Cheats.Add((New-Object XboxGameTrainer.ProgressCheat -Property @{Id=$id; Unlocked=$id -eq '00000003'}))
}
$progress.Challenges.Add($section)
$progress.Missions.Add((New-Object XboxGameTrainer.ProgressMission -Property @{Id='00000004';State='not passed'}))
$edit = New-Object XboxGameTrainer.ProgressEdit
$filter = [Func[string,bool]]{param($key) $key -in 'challenge.00000001','cheat.00000002','challenge.00000003','cheat.00000003','challenge.00000004'}
$select.Invoke($null, @($progress.PSObject.BaseObject, $edit.PSObject.BaseObject, $filter.PSObject.BaseObject))
if (($edit.Challenges -join ',') -ne '00000001' -or ($edit.Cheats -join ',') -ne '00000002' -or !$edit.Any) { throw 'Incorrect choice mapping' }
if ($edit.CheatsStoryFlag -or $edit.Overall -or $edit.CheatsAll -or $edit.ChallengeCategories.Contains($true)) { throw 'Unexpected bulk edit' }
$none = New-Object XboxGameTrainer.ProgressEdit
$select.Invoke($null, @($progress.PSObject.BaseObject, $none.PSObject.BaseObject, [Func[string,bool]]{param($key) $false}))
if ($none.Any) { throw 'An empty selection should not write the save' }
Write-Output 'Progress selection tests passed'

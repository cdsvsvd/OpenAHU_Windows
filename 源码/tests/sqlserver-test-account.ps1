param([string]$Dotnet,[string]$ApiPath)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if(-not $Dotnet){$Dotnet=(Get-Command dotnet).Source}
if(-not $ApiPath){$ApiPath=Join-Path $root 'src\OpenAHU.Api\bin\Release\net10.0\OpenAHU.Api.dll'}
$run=Join-Path $root ('artifacts\sql-test-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$checks=[Collections.Generic.List[string]]::new()
$proc=$null;$created=$null
function Assert($condition,$message){if(-not $condition){throw "FAIL: $message"};$checks.Add("PASS: $message")}
function Start-Api([bool]$test=$true){
 $env:OpenAHU__DatabaseProvider='SqlServer'
 $env:OpenAHU__SqlServerConnectionString='Server=localhost;Database=OpenAHU_CampusDemo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;'
 $env:OpenAHU__ActiveStudentId=if($test){'test-Y12345678'}else{''}
 $env:OpenAHU__SessionPath=Join-Path $run ('session-'+[Guid]::NewGuid().ToString('N')+'.json')
 $file=$Dotnet;$arguments='"'+$ApiPath+'"'
 if($ApiPath.EndsWith('.exe')){$file=$ApiPath;$arguments=$null}
 $start=@{FilePath=$file;WorkingDirectory=(Split-Path $ApiPath);PassThru=$true;WindowStyle='Hidden';RedirectStandardOutput=(Join-Path $run ('api-'+$checks.Count+'.log'));RedirectStandardError=(Join-Path $run ('error-'+$checks.Count+'.log'))}
 if($arguments){$start.ArgumentList=$arguments}
 $script:proc=Start-Process @start
 for($i=0;$i -lt 200;$i++){
  if($script:proc.HasExited){throw 'API exited during startup'}
  if(Test-Path $env:OpenAHU__SessionPath){$s=Get-Content $env:OpenAHU__SessionPath -Raw | ConvertFrom-Json;$script:url="http://127.0.0.1:$($s.port)/api/v1";$script:headers=@{'X-OpenAHU-Session'=$s.token};return}
  Start-Sleep -Milliseconds 100
 }
 throw 'No API handshake'
}
function Stop-Api{if($script:proc -and -not $script:proc.HasExited){$script:proc.Kill();$script:proc.WaitForExit()};$script:proc=$null}
function Call([string]$path,[string]$method='GET',$body=$null){$args=@{Uri=($script:url+'/'+$path);Headers=$script:headers;Method=$method;NoProxy=$true};if($null -ne $body){$args.ContentType='application/json; charset=utf-8';$args.Body=[Text.Encoding]::UTF8.GetBytes(($body|ConvertTo-Json -Depth 12 -Compress))};$result=Invoke-RestMethod @args;return $result}
function Rejected([string]$path,[int]$expected,$body=$null,[string]$method='POST'){
 try{Call $path $method $body|Out-Null;throw "Expected HTTP $expected"}catch{if(-not $_.Exception.Response){throw};Assert ([int]$_.Exception.Response.StatusCode -eq $expected) "$path rejects invalid request with HTTP $expected"}
}
try{
 Start-Api
 Assert ((Call 'health').databaseReady) 'Local SQL Server startup ready'
 Assert ((Call 'data-status').provider -eq 'LocalSqlServer') 'Provider is SQL Server'
 $profile=Call 'profile';Assert ($profile.account -eq 'Y12345678' -and $profile.isDemo) 'Dedicated fictional profile'
 Assert ($profile.gender -and $profile.college -and $profile.dormRoom -and $profile.identityStatus) 'Profile fields complete'
 $terms=@(Call 'terms');Assert ($terms.Count -eq 5) 'Five test terms isolated from existing terms'
 $current=$terms|Where-Object isCurrent;Assert (@($current).Count -eq 1) 'Exactly one current term'
 $courses=@(Call ('courses?termId='+$current.id));Assert ($courses.Count -eq 10) 'Ten current-term courses'
 $allGrades=@();foreach($t in $terms){$allGrades+=@(Call ('grades?termId='+$t.id))}
 Assert ($allGrades.Count -eq 42) 'All 42 course grade records loaded'
 Assert (@($allGrades|Where-Object {$null -ne $_.score -and $_.score -lt 60}).Count -ge 1) 'Failing grade fixture'
 Assert (@($allGrades|Where-Object {$null -eq $_.score}).Count -eq 1) 'Unpublished grade remains null'
 Assert (@($allGrades|Where-Object {$_.score -eq 60}).Count -ge 1) 'Passing boundary fixture'
 Assert (@($allGrades|Where-Object {$_.score -eq 100}).Count -ge 1) 'Maximum grade fixture'
 Assert (@($allGrades|Where-Object {$_.courseCode -and $_.courseType -and $_.scoreDetails}).Count -eq 42) 'Grade code, category and details populated'
 $exams=@(Call ('exams?termId='+$current.id));Assert ($exams.Count -eq 6) 'Six exam scenarios'
 Assert (@($exams|Where-Object {$_.seatNumber -and $_.location -and $_.startsAt}).Count -eq 5) 'Five exams include dates, rooms and seats'
 Assert ($null -eq $exams[-1].startsAt) 'Unscheduled exam sorts last'
 Assert (@($courses|Where-Object {$_.weekNumbers.Count -eq 9}).Count -ge 2) 'Odd and even week fixtures'
 $draft=@{termId=$current.id;name='SQL保存与重启测试';teacher='测试教师';location='测试教室';dayOfWeek=0;startSection=11;endSection=12;weekNumbers=@(19,20)}
 $created=Call 'local/courses' POST $draft;Assert ($created.id.StartsWith('local-')) 'Create course stored through SQL API'
 Rejected 'local/courses' 409 $draft
 $draft.name='SQL编辑后持久化测试';$updated=Call ('local/courses/'+$created.id) PUT $draft;Assert ($updated.name -eq $draft.name) 'Edit excludes own course from conflict check'
 $invalid=$draft.Clone();$invalid.endSection=10;Rejected 'local/courses' 400 $invalid
 $state=Call 'test-sharing/register' POST @{};Assert ($state.code -match '^\d{7}$' -and $state.code -ne '1234567') 'Own security code is random seven-digit number'
 $originalAllowed=$state.allowed;$originalBound=$state.bound
 Call 'test-sharing/publish' POST @{allowed=$true}|Out-Null
 Rejected 'test-sharing/bind' 400 @{code='7654321'}
 $partner=Call 'test-sharing/bind' POST @{code='1234567'}
 Assert (@($partner.courses).Count -eq 8) '1234567 loads eight virtual partner courses'
 Assert ((Call 'test-sharing/pair-status').accessible) 'Virtual partner access granted'
 $overlaps=@($partner.courses|Where-Object {$p=$_;@($courses|Where-Object {$_.dayOfWeek -eq $p.dayOfWeek -and $_.startSection -le $p.endSection -and $_.endSection -ge $p.startSection}).Count -gt 0})
 Assert ($overlaps.Count -ge 2) 'Virtual partner includes overlapping courses'
 Assert (@($partner.courses|Where-Object {$_.name -and $_.teacher -and $_.location -and $_.weekNumbers.Count -ge 9}).Count -eq 8) 'Virtual courses have complete schedule fields'
 Stop-Api;Start-Api
 Assert (@(Call ('courses?termId='+$current.id)|Where-Object id -eq $created.id).Count -eq 1) 'Created course survives restart'
 Assert ((Call 'test-sharing/register' POST @{}).code -eq $state.code) 'Own security code survives restart'
 Assert ((Call 'test-sharing/pair-status').bound) 'Demo binding survives restart'
 Call 'test-sharing/publish' POST @{allowed=$false}|Out-Null
 Assert (-not (Call 'test-sharing/pair-status').accessible) 'Permission switch blocks partner access'
 Rejected 'test-sharing/bind' 409 @{code='1234567'}
 Call 'test-sharing/publish' POST @{allowed=$true}|Out-Null
 Call 'test-sharing/unbind' POST @{}|Out-Null
 Assert (-not (Call 'test-sharing/pair-status').bound) 'Unbind clears virtual pair'
 Rejected 'test-sharing/restore' 409 @{code='1234567'}
 if($originalBound){Call 'test-sharing/bind' POST @{code='1234567'}|Out-Null}
 Call 'test-sharing/publish' POST @{allowed=$originalAllowed}|Out-Null
 Call ('local/courses/'+$created.id) DELETE|Out-Null;$created=$null
 Stop-Api;Start-Api $false
 Assert ((Call 'profile').id -eq 'demo-001') 'Existing default account unchanged'
 Assert (@(Call 'terms'|Where-Object {$_.id.StartsWith('test-')}).Count -eq 0) 'Test terms hidden from original account'
 Rejected 'test-sharing/register' 404 @{}
 $checks.Add('All SQL Server integration checks passed.')
 $checks|Set-Content (Join-Path $run 'results.txt') -Encoding utf8
 $checks|ForEach-Object{Write-Output $_}
 Write-Output ('Test log: '+(Join-Path $run 'results.txt'))
}finally{
 if($created -and $proc -and -not $proc.HasExited){try{Call ('local/courses/'+$created.id) DELETE|Out-Null}catch{}}
 Stop-Api
}

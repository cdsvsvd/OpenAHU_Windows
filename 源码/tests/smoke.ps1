# Windows PowerShell 5.1 / PowerShell 7：独立临时DB进行真实编译和HTTP联调。
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$api = Join-Path $root 'src\OpenAHU.Api\OpenAHU.Api.csproj'
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('OpenAHU-smoke-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
$env:OpenAHU__DatabasePath = Join-Path $tmp 'campus.db'
$env:OpenAHU__DatabaseProvider = 'Sqlite'
$env:OpenAHU__SessionPath = Join-Path $tmp 'session.json'
$proc = $null
function Assert($value,$message) { if(-not $value) { throw "FAIL: $message" } }
function Start-Api {
    $dll = Join-Path $root 'src\OpenAHU.Api\bin\Release\net10.0\OpenAHU.Api.dll'
    $script:proc = Start-Process -FilePath 'dotnet' -ArgumentList @('"' + $dll + '"') -PassThru -WindowStyle Hidden `
       -RedirectStandardOutput (Join-Path $tmp 'stdout.log') -RedirectStandardError (Join-Path $tmp 'stderr.log')
    for($i=0;$i -lt 100;$i++) {
        if(Test-Path $env:OpenAHU__SessionPath) {
            try {
                $s = Get-Content $env:OpenAHU__SessionPath -Raw -Encoding UTF8 | ConvertFrom-Json
                if($s.port -gt 0 -and $s.token -and $s.processId -eq $script:proc.Id) {return $s}
            } catch { }
        }
        if($script:proc.HasExited) { throw 'API unexpectedly exited; inspect temp logs' }
        Start-Sleep -Milliseconds 150
    }
    throw 'API failed to publish session.json in 15 sec'
}
function Stop-Api {
    if($script:proc -and -not $script:proc.HasExited) { $script:proc.Kill(); $script:proc.WaitForExit() }
    $script:proc = $null
    # abnormal stop simulates stale handshake; next boot must safely replace it
}
function ExpectStatus($url,$headers,[int]$expect,[string]$method='GET') {
    try { Invoke-WebRequest -Uri $url -Headers $headers -Method $method -UseBasicParsing | Out-Null; throw "Expected $expect, got 2xx" }
    catch {
        if(-not $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
        Assert ($status -eq $expect) "Expected HTTP $expect, got $status"
    }
}
function ExpectCourseRejection($url,$headers,$draft,[int]$expectedStatus,[string]$expectedCode,[string]$field='',[string]$method='POST') {
    $body=$draft | ConvertTo-Json -Depth 6 -Compress
    try {
        Invoke-RestMethod $url -Method $method -Headers $headers -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body)) | Out-Null
        throw "Expected HTTP $expectedStatus for rejected course"
    }
    catch {
        if(-not $_.Exception.Response) { throw }
        $status=[int]$_.Exception.Response.StatusCode
        Assert ($status -eq $expectedStatus) "Expected HTTP $expectedStatus, got $status"
        $details=$_.ErrorDetails.Message
        Assert (-not [string]::IsNullOrWhiteSpace($details)) 'Error response did not include JSON body'
        $errorBody=$details | ConvertFrom-Json
        Assert ($errorBody.code -eq $expectedCode) "Expected error code $expectedCode, got $($errorBody.code)"
        if($field) { Assert ($errorBody.message -match [regex]::Escape($field)) "Expected error message to reference field $field" }
    }
}
try {
    Write-Host 'Restoring and building (.NET 10 SDK required)...'
    dotnet restore $api; Assert ($LASTEXITCODE -eq 0) 'restore failed'
    dotnet build $api -c Release --no-restore; Assert ($LASTEXITCODE -eq 0) 'build failed'
    $s = Start-Api
    $h = @{ 'X-OpenAHU-Session' = $s.token }
    $base = $s.baseUrl + '/api/v1'
    $health = Invoke-RestMethod "$base/health" -Headers $h
    Write-Host ("Health response: " + ($health | ConvertTo-Json -Compress))
    Assert ($health.databaseReady -and $health.status -eq 'ok') 'health not ready'
    ExpectStatus "$base/terms" @{} 401
    ExpectStatus "$base/courses" $h 400
    ExpectStatus "$base/courses?termId=unknown" $h 404
    $terms = Invoke-RestMethod "$base/terms" -Headers $h
    Write-Host ("Demo terms count: " + $terms.Count)
    Assert ($terms.Count -ge 2) 'demo terms not seeded'
    $coursesBefore = Invoke-RestMethod "$base/courses?termId=term-2026-fall" -Headers $h
    Assert ($coursesBefore.Count -ge 3) 'demo courses not returned'
    $grades = Invoke-RestMethod "$base/grades?termId=term-2026-fall" -Headers $h
    Assert ($grades.Count -ge 3) 'demo grades not returned'
    # Member04: an unpublished grade is null, never 0; no fabricated GPA.
    $unpublished=@($grades | Where-Object courseId -eq 'course-003')
    Assert ($unpublished.Count -eq 1) 'missing unpublished grade fixture'
    Assert ($null -eq $unpublished[0].score) 'unpublished score became 0'
    Assert ($null -eq $unpublished[0].gradePoint) 'unpublished GPA was fabricated'
    $exams=Invoke-RestMethod "$base/exams?termId=term-2026-fall" -Headers $h
    Assert ($exams.Count -ge 3) 'exam fixture missing'
    Assert ($null -eq $exams[-1].startsAt) 'unscheduled exam must be last'
    Assert ($null -eq $exams[-1].endsAt) 'unscheduled exam end should be null'
    # Member04 regression matrix: bad fields, nonexistent term, time clash; no record
    # should be persisted by any of these rejected POST requests.
    $newCourse = @{ name='表单检验';teacher='';location='';dayOfWeek=5;
        startSection=7;endSection=8;weekNumbers=@(1,3,5);termId='term-2026-fall' }
    # Member04 proposed editing shared course rows across users. The current
    # /local/courses API must reject all seeded/shared course modifications.
    ExpectCourseRejection "$base/local/courses/course-001" $h $newCourse 404 'not_found' '' 'PUT'
    ExpectStatus "$base/local/courses/course-001" $h 404 'DELETE'
    $badName=$newCourse.Clone();$badName.name='   '
    ExpectCourseRejection "$base/local/courses" $h $badName 400 'invalid_request' 'name'
    $badTeacher=$newCourse.Clone();$badTeacher.teacher=('师'*101)
    ExpectCourseRejection "$base/local/courses" $h $badTeacher 400 'invalid_request' 'teacher'
    $badDay=$newCourse.Clone();$badDay.dayOfWeek=8
    ExpectCourseRejection "$base/local/courses" $h $badDay 400 'invalid_request' 'dayOfWeek'
    $badSections=$newCourse.Clone();$badSections.endSection=6
    ExpectCourseRejection "$base/local/courses" $h $badSections 400 'invalid_request' 'endSection'
    $duplicateWeeks=$newCourse.Clone();$duplicateWeeks.weekNumbers=@(1,1)
    ExpectCourseRejection "$base/local/courses" $h $duplicateWeeks 400 'invalid_request' 'weekNumbers'
    $outOfRangeWeeks=$newCourse.Clone();$outOfRangeWeeks.weekNumbers=@(1,19)
    ExpectCourseRejection "$base/local/courses" $h $outOfRangeWeeks 400 'invalid_request' 'weekNumbers'
    $badTerm=$newCourse.Clone();$badTerm.termId='term-not-found'
    ExpectCourseRejection "$base/local/courses" $h $badTerm 404 'not_found'
    $clash=$newCourse.Clone();$clash.dayOfWeek=1;$clash.startSection=1;$clash.endSection=2
    ExpectCourseRejection "$base/local/courses" $h $clash 409 'conflict'
    $coursesUnchanged=Invoke-RestMethod "$base/courses?termId=term-2026-fall" -Headers $h
    Assert ($coursesUnchanged.Count -eq $coursesBefore.Count) 'Rejected course unexpectedly changed the schedule'
    $payload = @{ name='  自动化测试课程  ';teacher='测试教师';location='测试楼';dayOfWeek=5;
        startSection=7;endSection=8;weekNumbers=@(1,3,5);termId='term-2026-fall' } | ConvertTo-Json -Depth 5 -Compress
    $created = Invoke-RestMethod "$base/local/courses" -Method POST -Headers $h -ContentType 'application/json; charset=utf-8' -Body ([System.Text.Encoding]::UTF8.GetBytes($payload))
    Assert ($created.id -like 'local-*') 'course was not created'
    Assert ($created.name -eq '自动化测试课程') 'trimmed name was not normalized'
    $id = $created.id
    Stop-Api
    $s = Start-Api
    $h = @{ 'X-OpenAHU-Session' = $s.token }; $base = $s.baseUrl + '/api/v1'
    $coursesAfter = Invoke-RestMethod "$base/courses?termId=term-2026-fall" -Headers $h
    Assert (($coursesAfter | Where-Object id -eq $id).Count -eq 1) 'course was not persisted after restart'
    $updatedBody = @{ name='已修改课程';teacher='测试教师';location='测试楼';dayOfWeek=5;
        startSection=7;endSection=8;weekNumbers=@(1,3,5);termId='term-2026-fall' } | ConvertTo-Json -Depth 5 -Compress
    $updated = Invoke-RestMethod "$base/local/courses/$id" -Method PUT -Headers $h -ContentType 'application/json; charset=utf-8' -Body ([System.Text.Encoding]::UTF8.GetBytes($updatedBody))
    Assert ($updated.name -eq '已修改课程') 'course update failed'
    # Member05: update the same record repeatedly with overlapping week keys.
    $secondBody = @{ name='二次修改课程';teacher='测试教师';location='测试楼';dayOfWeek=5;
        startSection=7;endSection=8;weekNumbers=@(1,5);termId='term-2026-fall' } | ConvertTo-Json -Depth 5 -Compress
    $secondUpdate = Invoke-RestMethod "$base/local/courses/$id" -Method PUT -Headers $h -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($secondBody))
    Assert ((@($secondUpdate.weekNumbers) -join ',') -eq '1,5') 'second update weeks differ'
    $thirdBody = @{ name='三次修改课程';teacher='测试教师';location='测试楼';dayOfWeek=5;
        startSection=7;endSection=8;weekNumbers=@(1,3,5);termId='term-2026-fall' } | ConvertTo-Json -Depth 5 -Compress
    $thirdUpdate = Invoke-RestMethod "$base/local/courses/$id" -Method PUT -Headers $h -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($thirdBody))
    Assert ((@($thirdUpdate.weekNumbers) -join ',') -eq '1,3,5') 'third update weeks differ'
    $freshCourses = Invoke-RestMethod "$base/courses?termId=term-2026-fall" -Headers $h
    $reloaded = @($freshCourses | Where-Object id -eq $id)
    Assert ($reloaded.Count -eq 1) 'repeatedly updated course missing'
    Assert ((@($reloaded[0].weekNumbers) -join ',') -eq '1,3,5') 'repeated update not persisted'
    ExpectStatus "$base/local/courses/course-003" $h 404 'DELETE'
    Invoke-RestMethod "$base/local/courses/$id" -Method DELETE -Headers $h | Out-Null
    $coursesAfterDelete = Invoke-RestMethod "$base/courses?termId=term-2026-fall" -Headers $h
    Assert (($coursesAfterDelete | Where-Object id -eq $id).Count -eq 0) 'course delete failed'
    Stop-Api
    # Invalid active student must not report a healthy database.
    $invalidActive = Join-Path $tmp 'invalid-active.db'
    # SQLite may use WAL; plain Copy-Item can silently omit committed WAL pages.
    & python -c 'import sqlite3,sys; src=sqlite3.connect(sys.argv[1]); dst=sqlite3.connect(sys.argv[2]); src.backup(dst); dst.close(); src.close()' (Join-Path $tmp 'campus.db') $invalidActive
    Assert ($LASTEXITCODE -eq 0) 'SQLite consistent backup failed'
    & python -c 'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("UPDATE app_settings SET setting_value=? WHERE setting_key=?",("ghost-student","active_demo_student_id")); c.commit(); c.close()' $invalidActive
    Assert ($LASTEXITCODE -eq 0) 'could not prepare invalid active student'
    $env:OpenAHU__DatabasePath = $invalidActive
    $s = Start-Api
    $h = @{ 'X-OpenAHU-Session' = $s.token }; $base = $s.baseUrl + '/api/v1'
    $invalidActiveHealth = Invoke-RestMethod "$base/health" -Headers $h
    Assert (($invalidActiveHealth.status -eq 'degraded') -and (-not $invalidActiveHealth.databaseReady)) 'orphaned student incorrectly reported ready'
    Stop-Api
    # A schema with a broken foreign key must not be opened/migrated.
    $invalidFk = Join-Path $tmp 'invalid-fk.db'
    & python -c 'import sqlite3,sys; src=sqlite3.connect(sys.argv[1]); dst=sqlite3.connect(sys.argv[2]); src.backup(dst); dst.close(); src.close()' (Join-Path $tmp 'campus.db') $invalidFk
    Assert ($LASTEXITCODE -eq 0) 'SQLite foreign-key fixture backup failed'
    & python -c 'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("PRAGMA foreign_keys=OFF"); c.execute("INSERT INTO course_weeks(course_id,week_number) VALUES (?,?)",("missing-course",1)); c.commit(); c.close()' $invalidFk
    Assert ($LASTEXITCODE -eq 0) 'could not prepare invalid foreign key fixture'
    $env:OpenAHU__DatabasePath = $invalidFk
    $s = Start-Api
    $h = @{ 'X-OpenAHU-Session' = $s.token }; $base = $s.baseUrl + '/api/v1'
    $invalidFkHealth = Invoke-RestMethod "$base/health" -Headers $h
    Assert (($invalidFkHealth.status -eq 'degraded') -and (-not $invalidFkHealth.databaseReady)) 'broken foreign key database incorrectly reported ready'
    Stop-Api
    # Malformed persisted date/time strings should not escape as generic 500 errors.
    $badTermDatabase=Join-Path $tmp 'invalid-date.db'
    & python -c 'import sqlite3,sys; a=sqlite3.connect(sys.argv[1]); b=sqlite3.connect(sys.argv[2]); a.backup(b); b.close(); a.close()' (Join-Path $tmp 'campus.db') $badTermDatabase
    Assert ($LASTEXITCODE -eq 0) 'unable to prepare date fixture'
    & python -c 'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("UPDATE terms SET start_date = ? WHERE id = ?",("bad-date","term-2026-fall")); c.commit(); c.close()' $badTermDatabase
    Assert ($LASTEXITCODE -eq 0) 'unable to invalidate term date'
    $env:OpenAHU__DatabasePath=$badTermDatabase
    $s=Start-Api
    $h=@{ 'X-OpenAHU-Session' = $s.token };$base=$s.baseUrl+'/api/v1'
    ExpectStatus "$base/terms" $h 503
    Stop-Api

    $badExamDatabase=Join-Path $tmp 'invalid-exam.db'
    & python -c 'import sqlite3,sys; a=sqlite3.connect(sys.argv[1]); b=sqlite3.connect(sys.argv[2]); a.backup(b); b.close(); a.close()' (Join-Path $tmp 'campus.db') $badExamDatabase
    Assert ($LASTEXITCODE -eq 0) 'unable to prepare exam fixture'
    & python -c 'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.execute("UPDATE exams SET starts_at=?, ends_at=? WHERE id=?",("invalid","invalid-z","exam-001")); c.commit(); c.close()' $badExamDatabase
    Assert ($LASTEXITCODE -eq 0) 'unable to invalidate exam time'
    $env:OpenAHU__DatabasePath=$badExamDatabase
    $s=Start-Api
    $h=@{ 'X-OpenAHU-Session' = $s.token };$base=$s.baseUrl+'/api/v1'
    ExpectStatus "$base/exams?termId=term-2026-fall" $h 503
    Stop-Api
    # Member 05 safety regression: unmanaged SQLite files must not be adopted or overwritten.
    Stop-Api
    $unmanaged = Join-Path $tmp 'unmanaged.db'
    & python -c 'import sqlite3,sys; db=sqlite3.connect(sys.argv[1]); db.execute("CREATE TABLE user_notes (id INTEGER PRIMARY KEY,note TEXT NOT NULL)"); db.execute("INSERT INTO user_notes(note) VALUES (?)",("keep-this-row",)); db.commit(); db.close()' $unmanaged
    Assert ($LASTEXITCODE -eq 0) 'could not create unmanaged database for smoke test'
    $env:OpenAHU__DatabasePath = $unmanaged
    $s = Start-Api
    $h = @{ 'X-OpenAHU-Session' = $s.token }; $base = $s.baseUrl + '/api/v1'
    $unsafeHealth = Invoke-RestMethod "$base/health" -Headers $h
    Assert (($unsafeHealth.status -eq 'degraded') -and (-not $unsafeHealth.databaseReady)) 'unmanaged database incorrectly reported ready'
    ExpectStatus "$base/terms" $h 503
    Stop-Api
    & python -c 'import sqlite3,sys; db=sqlite3.connect(sys.argv[1]); assert db.execute("SELECT note FROM user_notes").fetchone()==("keep-this-row",); assert db.execute("SELECT name FROM sqlite_master WHERE name=?",("__EFMigrationsHistory",)).fetchone() is None; db.close()' $unmanaged
    Assert ($LASTEXITCODE -eq 0) 'unmanaged database was modified'
    Write-Host 'PASS: health / session / validation / unpublished grades / exam sorting / shared-course rejection / invalid dates / CRUD / persistence / DB guards'
    Write-Host 'Building Windows WPF desktop shell and page verification executable...'
    $desktopProject=Join-Path $root 'src\OpenAHU.Desktop\OpenAHU.Desktop.csproj'
    $verificationProject=Join-Path $root 'src\OpenAHU.Desktop\Features\Verification\OpenAHU.Features.Verification.csproj'
    dotnet restore $desktopProject; Assert ($LASTEXITCODE -eq 0) 'WPF desktop restore failed'
    dotnet build $desktopProject -c Release --no-restore; Assert ($LASTEXITCODE -eq 0) 'WPF desktop build failed'
    dotnet restore $verificationProject; Assert ($LASTEXITCODE -eq 0) 'WPF verification restore failed'
    dotnet build $verificationProject -c Release --no-restore; Assert ($LASTEXITCODE -eq 0) 'WPF verification build failed'
    $verificationDll=Join-Path $root 'src\OpenAHU.Desktop\Features\Verification\bin\Release\net10.0-windows\OpenAHU.Features.Verification.dll'
    dotnet $verificationDll
    Assert ($LASTEXITCODE -eq 0) 'WPF page behavior assertions failed'
    Write-Host 'PASS: WPF desktop compile, feature project compile and verification assertions'

}
catch {
    Write-Host ("Smoke test failure: " + $_.Exception.Message)
    foreach($logName in @('stdout.log','stderr.log')) {
        $logPath = Join-Path $tmp $logName
        if(Test-Path $logPath) {
            Write-Host "--- $logName (last 120 lines) ---"
            Get-Content $logPath -Tail 120 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    Stop-Api
    Remove-Item Env:\OpenAHU__DatabasePath -ErrorAction SilentlyContinue
    Remove-Item Env:\OpenAHU__SessionPath -ErrorAction SilentlyContinue
    Write-Host "Temporary smoke folder: $tmp"
}

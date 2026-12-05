USE [OpenAHU_CampusDemo];
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.student_profiles',N'U') IS NULL
CREATE TABLE dbo.student_profiles(student_id nvarchar(100) NOT NULL PRIMARY KEY REFERENCES dbo.students(id),account nvarchar(100) NULL,gender nvarchar(20) NULL,identity_status nvarchar(60) NULL,identity_type nvarchar(60) NULL,residence_status nvarchar(40) NULL,dorm_building nvarchar(100) NULL,dorm_room nvarchar(40) NULL,position nvarchar(100) NULL,data_origin nvarchar(100) NULL);
IF OBJECT_ID(N'dbo.course_details',N'U') IS NULL
CREATE TABLE dbo.course_details(course_id nvarchar(100) NOT NULL PRIMARY KEY REFERENCES dbo.courses(id),course_type nvarchar(60) NULL,data_origin nvarchar(100) NULL);
IF OBJECT_ID(N'dbo.exam_seats',N'U') IS NULL
CREATE TABLE dbo.exam_seats(exam_id nvarchar(100) NOT NULL REFERENCES dbo.exams(id),student_id nvarchar(100) NOT NULL REFERENCES dbo.students(id),seat_number nvarchar(40) NULL,data_origin nvarchar(100) NULL,CONSTRAINT pk_exam_seats PRIMARY KEY(exam_id,student_id));
IF NOT EXISTS(SELECT 1 FROM dbo.app_settings WHERE setting_key=N'demo_completion_version')
BEGIN
INSERT dbo.student_profiles(student_id,account,gender,identity_status,identity_type,residence_status,dorm_building,dorm_room,position,data_origin)
SELECT s.id,CASE s.id WHEN N'demo-001' THEN N'Y124322007' ELSE N'DEMO002' END,CASE s.id WHEN N'demo-001' THEN N'男' ELSE N'女' END,N'激活',N'本科生',N'在校住宿',N'演示校区学生公寓3号楼',CASE s.id WHEN N'demo-001' THEN N'617' ELSE N'618' END,N'学生',N'用户授权编造的虚构演示数据'
FROM dbo.students s WHERE s.id IN(N'demo-001',N'demo-002') AND NOT EXISTS(SELECT 1 FROM dbo.student_profiles p WHERE p.student_id=s.id);
INSERT dbo.course_details(course_id,course_type,data_origin)
SELECT c.id,CASE WHEN c.id=N'course-004' THEN N'专业选修' WHEN c.id LIKE N'local-%' THEN N'本地课程' ELSE N'专业必修' END,N'用户授权编造的虚构演示数据'
FROM dbo.courses c WHERE (c.id IN(N'course-001',N'course-002',N'course-003',N'course-004') OR c.id LIKE N'local-%') AND NOT EXISTS(SELECT 1 FROM dbo.course_details d WHERE d.course_id=c.id);
-- Only the known demonstration records are supplemented. Never overwrite supplied values.
UPDATE dbo.grades SET score=83 WHERE student_id IN(N'demo-001',N'demo-002') AND course_id IN(N'course-001',N'course-002',N'course-003',N'course-004') AND score IS NULL;
UPDATE dbo.grades SET grade_point=CASE WHEN score>=90 THEN 4.0 WHEN score>=85 THEN 3.7 WHEN score>=80 THEN 3.3 WHEN score>=75 THEN 3.0 WHEN score>=70 THEN 2.7 WHEN score>=60 THEN 2.0 ELSE 0 END
WHERE student_id IN(N'demo-001',N'demo-002') AND course_id IN(N'course-001',N'course-002',N'course-003',N'course-004') AND grade_point IS NULL AND score IS NOT NULL;
INSERT dbo.grades(student_id,course_id,credits,score,grade_point)
SELECT e.student_id,e.course_id,3.0,85,3.7 FROM dbo.enrollments e WHERE e.student_id IN(N'demo-001',N'demo-002') AND e.course_id IN(N'course-001',N'course-002',N'course-003',N'course-004') AND NOT EXISTS(SELECT 1 FROM dbo.grades g WHERE g.student_id=e.student_id AND g.course_id=e.course_id);
UPDATE dbo.exams SET starts_at=COALESCE(starts_at,N'2026-12-25T14:00:00+08:00'),ends_at=COALESCE(ends_at,N'2026-12-25T16:00:00+08:00'),location=COALESCE(NULLIF(location,N''),N'演示楼D403') WHERE id=N'exam-003';
INSERT dbo.exams(id,course_id,starts_at,ends_at,location)
SELECT N'exam-004',N'course-004',N'2027-06-21T09:00:00+08:00',N'2027-06-21T11:00:00+08:00',N'演示楼D404' WHERE EXISTS(SELECT 1 FROM dbo.courses WHERE id=N'course-004') AND NOT EXISTS(SELECT 1 FROM dbo.exams WHERE course_id=N'course-004') AND NOT EXISTS(SELECT 1 FROM dbo.exams WHERE id=N'exam-004');
INSERT dbo.exam_seats(exam_id,student_id,seat_number,data_origin)
SELECT x.id,e.student_id,RIGHT(N'00'+CONVERT(nvarchar(10),ROW_NUMBER() OVER(PARTITION BY x.id ORDER BY e.student_id)+11),2),N'用户授权编造的虚构演示数据' FROM dbo.exams x JOIN dbo.enrollments e ON e.course_id=x.course_id WHERE e.student_id IN(N'demo-001',N'demo-002') AND x.id IN(N'exam-001',N'exam-002',N'exam-003',N'exam-004') AND NOT EXISTS(SELECT 1 FROM dbo.exam_seats s WHERE s.exam_id=x.id AND s.student_id=e.student_id);
INSERT dbo.app_settings(setting_key,setting_value) VALUES(N'demo_completion_version',N'2026-11-27-v1'),(N'demo_completion_origin',N'用户授权编造；成绩绩点为演示计算，不代表学校算法');
END;
IF NOT EXISTS(SELECT 1 FROM dbo.app_settings WHERE setting_key=N'data_updated_at_utc')
INSERT dbo.app_settings(setting_key,setting_value) VALUES(N'data_updated_at_utc',CONVERT(nvarchar(40),SYSUTCDATETIME(),127)+N'Z');
COMMIT;
SELECT N'DEMO_COMPLETION_OK' AS result;

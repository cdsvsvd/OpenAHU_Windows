using System.Data;
using Microsoft.EntityFrameworkCore;
namespace OpenAHU.Infrastructure;
// Additive, normalized details. Core imported and v3 tables are left intact.
public static class CampusSupplementStore
{
 public static async Task<List<Dictionary<string,string?>>> ReadAsync(CampusDbContext db,string sql,string? studentId,CancellationToken ct)
 {
  var connection=db.Database.GetDbConnection();var opened=connection.State!=ConnectionState.Open;
  if(opened)await connection.OpenAsync(ct);
  try{
   await using var command=connection.CreateCommand();command.CommandText=sql;
   if(studentId is not null){var parameter=command.CreateParameter();parameter.ParameterName="@sid";parameter.Value=studentId;command.Parameters.Add(parameter);}
   var result=new List<Dictionary<string,string?>>();await using var reader=await command.ExecuteReaderAsync(ct);
   while(await reader.ReadAsync(ct)){var row=new Dictionary<string,string?>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<reader.FieldCount;i++)row[reader.GetName(i)]=reader.IsDBNull(i)?null:reader.GetValue(i).ToString();result.Add(row);}return result;
  }finally{if(opened)await connection.CloseAsync();}
 }
 public static async Task EnsureSqliteAsync(CampusDbContext db,CancellationToken ct)
 {
  if(db.Database.IsSqlServer()){
   await db.Database.ExecuteSqlRawAsync("""
   IF OBJECT_ID(N'dbo.student_profiles',N'U') IS NULL
   CREATE TABLE dbo.student_profiles(student_id nvarchar(100) NOT NULL PRIMARY KEY REFERENCES dbo.students(id),account nvarchar(100),gender nvarchar(20),identity_status nvarchar(60),identity_type nvarchar(60),residence_status nvarchar(40),dorm_building nvarchar(100),dorm_room nvarchar(40),position nvarchar(100),data_origin nvarchar(100));
   IF OBJECT_ID(N'dbo.course_details',N'U') IS NULL
   CREATE TABLE dbo.course_details(course_id nvarchar(100) NOT NULL PRIMARY KEY REFERENCES dbo.courses(id),course_type nvarchar(60),data_origin nvarchar(100));
   IF OBJECT_ID(N'dbo.exam_seats',N'U') IS NULL
   CREATE TABLE dbo.exam_seats(exam_id nvarchar(100) NOT NULL REFERENCES dbo.exams(id),student_id nvarchar(100) NOT NULL REFERENCES dbo.students(id),seat_number nvarchar(40),data_origin nvarchar(100),PRIMARY KEY(exam_id,student_id));
   """,ct);
   return;
  }
  if(!db.Database.IsSqlite())return;
  await db.Database.ExecuteSqlRawAsync("""
  CREATE TABLE IF NOT EXISTS student_profiles(student_id TEXT PRIMARY KEY REFERENCES students(id), account TEXT, gender TEXT, identity_status TEXT, identity_type TEXT, residence_status TEXT, dorm_building TEXT, dorm_room TEXT, position TEXT, data_origin TEXT);
  CREATE TABLE IF NOT EXISTS course_details(course_id TEXT PRIMARY KEY REFERENCES courses(id), course_type TEXT, data_origin TEXT);
  CREATE TABLE IF NOT EXISTS exam_seats(exam_id TEXT NOT NULL REFERENCES exams(id), student_id TEXT NOT NULL REFERENCES students(id), seat_number TEXT, data_origin TEXT, PRIMARY KEY(exam_id,student_id));
  """,ct);
 }
}

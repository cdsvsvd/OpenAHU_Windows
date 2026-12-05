using OpenAHU.Contracts.Local;
using OpenAHU.Infrastructure;

namespace OpenAHU.Api.Endpoints;

internal static class TestSharingEndpoints
{
    internal sealed record Access(bool Allowed);
    internal sealed record CodeInput(string Code);
    internal static void MapTestSharing(this IEndpointRouteBuilder routes)
    {
        var group=routes.MapGroup("/api/v1/test-sharing");
        group.AddEndpointFilter(async(context,next)=>context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["OpenAHU:ActiveStudentId"]==LocalTestAccount.StudentId?await next(context):Results.NotFound());
        group.MapPost("/register",async(CampusDbContext db,HttpContext ctx)=>Results.Ok(await TestSharingStore.GetAsync(db,ctx.RequestAborted)));
        group.MapPost("/publish",async(Access request,CampusDbContext db,HttpContext ctx)=>Results.Ok(await TestSharingStore.PublishAsync(db,request.Allowed,ctx.RequestAborted)));
        group.MapPost("/bind",async(CodeInput request,CampusDbContext db,HttpContext ctx)=>Results.Ok(await TestSharingStore.BindAsync(db,request.Code,false,ctx.RequestAborted)));
        group.MapPost("/restore",async(CodeInput request,CampusDbContext db,HttpContext ctx)=>Results.Ok(await TestSharingStore.BindAsync(db,request.Code,true,ctx.RequestAborted)));
        group.MapGet("/pair-status",async(CampusDbContext db,HttpContext ctx)=>{var s=await TestSharingStore.GetAsync(db,ctx.RequestAborted);return Results.Ok(new{Bound=s.Bound,Accessible=s.Bound&&s.Allowed});});
        group.MapPost("/unbind",async(CampusDbContext db,HttpContext ctx)=>{await TestSharingStore.UnbindAsync(db,ctx.RequestAborted);return Results.Ok(new{Ok=true});});
    }
}

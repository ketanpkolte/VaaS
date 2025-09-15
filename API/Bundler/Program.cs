using Microsoft.AspNetCore.Mvc;
using Bundler.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();


if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();



app.MapPost("/apply", ([FromForm] IFormFile bundle) =>
{
    return ApplyChanges(bundle);
})
.WithName("apply");

app.Run();

static IResult ApplyChanges(IFormFile bundle)
{
    if (bundle == null) return Results.Ok("No bundle uploaded.");

    string tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
    using (var fs = new FileStream(tempPath, FileMode.Create))
        bundle.CopyTo(fs);

    BundlerService bundleMerger = new BundlerService();
    var result = bundleMerger.ApplyBundle(tempPath, "main");

    return Results.Ok(result);
}
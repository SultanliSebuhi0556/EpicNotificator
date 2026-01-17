using EpicNotificator;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<TokenOptions>(builder.Configuration.GetSection(nameof(TokenOptions)));
builder.Services.AddHostedService<BackGroundService>();

var app = builder.Build();
app.Run();
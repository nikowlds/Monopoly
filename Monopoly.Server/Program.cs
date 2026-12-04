using Microsoft.AspNetCore.Builder;
using Monopoly.Server;

WebApplication app = ServerApp.Build(args);
app.Run();

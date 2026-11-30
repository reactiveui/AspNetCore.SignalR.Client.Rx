// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace SignalRChat;

/// <summary>Hosts the SignalR sample application.</summary>
public static class Program
{
    /// <summary>Runs the sample application.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A task that represents the application lifetime.</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateSlimBuilder(args);

        _ = builder.Services.AddSignalR().AddJsonProtocol(static options => options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, ChatJsonContext.Default));
        _ = builder.Services.AddCors(static options =>
        {
            options.AddDefaultPolicy(
                static policyBuilder =>
                {
                    _ = policyBuilder.WithOrigins("https://example.com")
                        .AllowAnyHeader()
                        .WithMethods("GET", "POST")
                        .AllowCredentials();
                });
        });

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            _ = app.UseHsts();
        }

        _ = app.UseHttpsRedirection();
        _ = app.UseDefaultFiles();
        _ = app.UseStaticFiles();

        // UseCors must be called before MapHub.
        _ = app.UseCors();
        _ = app.MapHub<ChatHub>("/chatHub");

        await app.RunAsync().ConfigureAwait(false);
    }
}

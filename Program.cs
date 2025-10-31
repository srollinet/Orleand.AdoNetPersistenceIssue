using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MariaDb;

// Start MariaDB test container with Orleans AdoNet Persistence initialization scripts
var builder = new MariaDbBuilder();
var initScriptFiles = Directory.GetFiles("AdoNetInitScripts");
foreach (var sourceFilePath in initScriptFiles)
{
    var destFilePath = "/docker-entrypoint-initdb.d/" + Path.GetFileName(sourceFilePath);
    builder = builder.WithResourceMapping(new FileInfo(sourceFilePath), new FileInfo(destFilePath));
}

var testContainer = builder.Build();
await testContainer.StartAsync();

// Configure the host
using var host = new HostBuilder()
    .UseOrleans(builder =>
    {
        builder.UseLocalhostClustering();
        //builder.AddMemoryGrainStorageAsDefault(); Everything works fine with memory storage
        builder.AddAdoNetGrainStorageAsDefault(options =>
        {
            options.Invariant = "MySql.Data.MySqlConnector";
            options.ConnectionString = testContainer.GetConnectionString();
        });
    })
    .Build();

// Start the host
await host.StartAsync();

// Get the grain factory
var grainFactory = host.Services.GetRequiredService<IGrainFactory>();

var grain1 = grainFactory.GetGrain<IGrain1>(0);
await grain1.StoreValue("Hello, Grain 1!");

/*
 * Unhandled exception. Orleans.Runtime.OrleansException: Error from storage provider AdoNetGrainStorage.state during ReadStateAsync for grain grain2/0 
 * Exc level 0: Newtonsoft.Json.JsonSerializationException: Type specified in JSON 'GrainState1, Orleand.AdoNetPersistenceIssue, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null' is not compatible with 'GrainState2, Orleand.AdoNetPersistenceIssue, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'. Path '$type', line 1, position 64.
 */
var grain2 = grainFactory.GetGrain<IGrain2>(0);
await grain2.StoreValue(42);

Console.WriteLine($"Grain1 Value: {await grain1.GetValue()}");
Console.WriteLine($"Grain2 Value: {await grain2.GetValue()}");

Console.WriteLine("Press Enter to terminate...");
Console.ReadLine();
await host.StopAsync();

public interface IGrain1 : IGrainWithIntegerKey
{
    Task StoreValue(string value);
    Task<string> GetValue();
}

public interface IGrain2 : IGrainWithIntegerKey
{
    Task StoreValue(int value);
    Task<int> GetValue();
}

public sealed class Grain1 : Grain<GrainState1>, IGrain1
{
    public async Task StoreValue(string value)
    {
        State.Value = value;
        await WriteStateAsync();
    }
    
    public Task<string> GetValue()
    {
        return Task.FromResult(State.Value);
    }
}

public sealed class GrainState1
{
    public string Value { get; set; }
}

public sealed class Grain2 : Grain<GrainState2>, IGrain2
{
    public async Task StoreValue(int value)
    {
        State.Value = value;
        await WriteStateAsync();
    }
    
    public Task<int> GetValue()
    {
        return Task.FromResult(State.Value);
    }
}

public sealed class GrainState2
{
    public int Value { get; set; }
}
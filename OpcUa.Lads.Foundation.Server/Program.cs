// LADS LuminescenceReader sample server: the C# counterpart of the LADS workshop
// (https://github.com/opcua-lads/workshop, src/lads-server.ts). The steps below keep the
// workshop's numbering, so both servers can be followed side by side.

using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Opc.Ua.Machinery.Server;
using Opc.Ua.Server.Hosting;
using OpcUa.Lads.Foundation.Server;
using OpcUa.Lads.Foundation.Server.Steps;
using Serilog;
using Serilog.Events;

var builder = Host.CreateApplicationBuilder(args);

// At which level is the workshop currently (same as `workshopStep` in lads-server.ts).
// Pick another step from the command line: dotnet run -- --step 1
Workshop.Step = builder.Configuration.GetValue("step", Workshop.LatestStep);

//---------------------------------------------------------------
// Step 0: adjust the OPC UA stack's log level
//---------------------------------------------------------------
// The OPC UA stack logs through Microsoft.Extensions.Logging; Serilog writes it to the
// console. Only errors from the stack are shown, so the workshop's own messages stand out.
builder.Services.AddSerilog(logger => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Opc.Ua", LogEventLevel.Error)
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console());

//---------------------------------------------------------------
// Step 1: load the required OPC UA nodesets and start the server
//---------------------------------------------------------------
// The workshop loads six nodeset files. Here, the OPC UA base nodeset is part of the stack,
// the LADS package brings the LADS, Machinery, AMB and DI nodesets, and the
// LuminescenceReader nodeset is compiled into LuminescenceReaderNodeManager at build time.
const string uri = "LADS-SampleServer";
const int port = 26543;
var endpointUrl = $"opc.tcp://{Dns.GetHostName()}:{port}";

var server = builder.Services
    .AddOpcUa()
    .AddServer(options =>
    {
        // basic information about the server
        options.ApplicationName = "LADS LuminescenceReader";
        options.ApplicationUri = $"urn:{Dns.GetHostName()}:{uri}";
        options.ProductUri = uri;
        options.EndpointUrls.Add(endpointUrl);
        options.PkiRoot = Path.Combine(AppContext.BaseDirectory, "pki");

        // Workshop settings, to make connecting with a generic client such as UaExpert
        // easy. Do not use them in production:
        // - accept every client certificate and offer an unencrypted endpoint,
        // - let anonymous users write values and call methods (since 2.0, the stack only
        //   lets anonymous users browse and read by default).
        options.AutoAcceptUntrustedCertificates = true;
        options.IncludeUnsecurePolicyNone = true;
        options.AnonymousAccess = AnonymousAccess.Unrestricted;
    })
    // nodesets used by the server: LADS and its dependencies (with the DI DeviceSet) ...
    .AddMachinery(machinery => machinery.Parts = MachineryParts.BuildingBlocks)
    .AddLadsToMachinery()
    // ... and the LuminescenceReader device
    .AddNodeManager<LuminescenceReaderNodeManagerFactory>()
    .AddStartupTask(async (_, server, cancellationToken) =>
    {
        Log.Information("Step 1: server is ready on {Endpoint}", endpointUrl);
        
        // the next steps work with the LuminescenceReader device (see LuminescenceReaderNodeManager)
        foreach (var nodeManager in server.FindNodeManagers<LuminescenceReaderNodeManager>())
        {
            await nodeManager.OnServerStartedAsync(cancellationToken);
        }

        Log.Information("CTRL+C to stop");
    });

//---------------------------------------------------------------
// Step 13: serve tag-variable aliases
//---------------------------------------------------------------
// The server answers alias lookups from an alias store, and shows its aliases as nodes under
// Aliases/TagVariables. Step 13 (see Steps/Step13Aliases.cs) fills the store.
if (Workshop.Step >= 13)
{
    server
        .AddAliasNameStore(Step13Aliases.TagVariables)
        .ConfigureAliasNames(options => options.MaterializeAliasNodes = true);
}

// start the server and run until CTRL+C
await builder.Build().RunAsync();

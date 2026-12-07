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
string endpointUrl = $"opc.tcp://{Dns.GetHostName()}:{port}";

builder.Services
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
    .AddStartupTask((_, _, _) =>
    {
        Log.Information("Step 1: server is ready on {Endpoint}", endpointUrl);
        Log.Information("CTRL+C to stop");
        return ValueTask.CompletedTask;
    });

// start the server and run until CTRL+C
await builder.Build().RunAsync();

namespace OpcUa.Lads.Foundation.Server
{
    /// <summary>
    /// Selects how many workshop steps the server runs.
    /// </summary>
    public static class Workshop
    {
        /// <summary>The highest step this server implements.</summary>
        public const int LatestStep = 1;

        /// <summary>The step to stop at, like <c>workshopStep</c> in lads-server.ts.</summary>
        public static int Step { get; set; } = LatestStep;
    }
}

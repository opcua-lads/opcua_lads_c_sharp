# LADS workshop - LADS LuminescenceReader (C# with OPC Foundation libraries)

This is an OPC UA server for the LuminescenceReader device model, made to help people get started with [LADS OPC UA](https://www.linkedin.com/company/lads-opc-ua/) servers in C#.

It is the C# counterpart of the [LADS workshop](https://github.com/opcua-lads/workshop) (node-opcua, TypeScript) and keeps its step numbering, so you can follow both side by side. It uses the [OPC Foundation .NET Standard stack](https://github.com/OPCFoundation/UA-.NETStandard) 2.0 and its LADS packages.

## Installation

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Open the solution in your preferred IDE (Visual Studio 2026, Visual Studio Code, Rider, ...) or use the command line. The NuGet packages are restored on the first build.

The C# classes for the LuminescenceReader model are generated from [`NodeSets/LuminescenceReader.xml`](OpcUa.Lads.Foundation.Server/NodeSets/README.md) at build time, so there is no separate code-generation step.

## Usage

Start the server from the repository root:

```
dotnet run --project OpcUa.Lads.Foundation.Server
```

The server listens on `opc.tcp://<hostname>:26543`, the same port as the workshop server. Connect with any OPC UA client, for example [UaExpert](https://www.unified-automation.com/products/development-tools/uaexpert.html).

To stop at an earlier workshop step (like `workshopStep` in the workshop's `lads-server.ts`):

```
dotnet run --project OpcUa.Lads.Foundation.Server -- --step 1
```

> **Attention:** to make the workshop easy, the server accepts every client certificate, offers an unencrypted endpoint and lets anonymous users write values and call methods. Do not use these settings in production (see `Program.cs`).

## Workshop steps

Steps 0 and 1 are in `Program.cs`. Each later step is a class in [`Steps`](OpcUa.Lads.Foundation.Server/Steps), such as `Step04UpdateValues`. The steps share a simulated device, [`LuminescenceReaderSimulation`](OpcUa.Lads.Foundation.Server/LuminescenceReaderSimulation.cs), which holds the workshop's internal variables (target and current temperature, whether the controller is on), and [`LuminescenceReaderNodeManager`](OpcUa.Lads.Foundation.Server/LuminescenceReaderNodeManager.cs) runs them in order. Steps that attach code to the device (value updates, write and method handlers, history, events) register it while the server builds its address space, through the typed builder the source generator creates from the nodeset. Everything else runs in workshop order once the server is ready.

| Step | Topic | Status |
| --- | --- | --- |
| 0 | Adjust the OPC UA stack's log level | Done |
| 1 | Load the nodesets and start the server | Done |
| 2 | Find the devices in the DI `DeviceSet` | Done |
| 3 | Access the device as a LuminescenceReader | Done |
| 4 | Update variables from the device (temperature, luminescence) | Done |
| 5 | React to variable writes (target temperature, with range check) | Done |
| 6 | Value history (temperature) | Done |
| 7 | State machines and their methods (temperature controller) | Done |
| 8 | Events on state and value changes | Done |
| 9 | Run programs and create results | Planned |
| 10 | Cover state machine | Planned |
| 11 | Waste pump (two-state control function) | Planned |
| 12 | Device-level state machines and event propagation | Planned |
| 13 | Tag-variable aliases | Planned |

## Disclaimer

The code comes without any warranty!

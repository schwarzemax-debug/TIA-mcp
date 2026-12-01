using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml;
using TiaMcpServer.ModelContextProtocol;
using TiaMcpServer.Siemens;

namespace TiaMcpServer
{
    public class Program
    {

        public static async Task Main(string[] args)
        {
            var options = CliOptions.ParseArgs(args);
            CliOptions.Current = options;

            Engineering.TiaMajorVersion = options.TiaMajorVersion ?? 21;

            // Set before the --doctor branch below, which reports the write mode, and before the
            // host registers its tool types.
            WritePolicy.AllowWrite = options.AllowWrite;

            // Before the host registers its tool types: Apply reads the presets.
            ToolDefaults.Configure(options);

            // Registers the own Siemens.Engineering.* resolver (TIA installation path from the registry).
            // No Siemens.Collaboration.Net packages any more: their unsigned DLLs are blocked by
            // Smart App Control, which killed the server before the MCP handshake.
            Openness.Initialize(Engineering.TiaMajorVersion);

            // '--doctor' only reports the environment - it must run before the user group gate below,
            // because a missing group membership is one of the things it is meant to diagnose.
            if (options.Doctor)
            {
                RunDoctor();
                return;
            }

            // Ensure user is in user group 'Siemens TIA Openness'
            if (await Openness.IsUserInGroup())
            {
                await RunStdioHost(options);
            }
            else
            {
                // stdout is the MCP stdio channel - never write plain text there.
                Console.Error.WriteLine("User is not in the required group 'Siemens TIA Openness'. Exiting...");
                Environment.ExitCode = 2;
            }
        }

        /// <summary>
        /// Prints the environment diagnostics of the '--doctor' command. Read-only: it neither
        /// connects to TIA Portal nor changes user group membership.
        /// </summary>
        public static void RunDoctor()
        {
            try
            {
                // Fully qualified: 'Diagnostics' alone would collide with the System.Diagnostics namespace.
                var report = TiaMcpServer.Siemens.Diagnostics.Run(new Portal(), WritePolicy.AllowWrite, CliOptions.Current);

                Console.WriteLine(report.Text);
            }
            catch (Exception ex)
            {
                // A diagnostics command must report a problem, not crash with a stack trace.
                Console.Error.WriteLine($"Diagnose failed: {ex.Message}");
                Environment.ExitCode = 1;
            }
        }

        /// <summary>
        /// The read-only tools are always registered. The project-mutating tools are the
        /// McpServer methods marked [WriteTool]; they are only registered with '--allow-write',
        /// which is what keeps them out of 'tools/list' rather than merely refusing them when
        /// called. Tools are created one by one (the SDK's type-based registration would take
        /// every [McpServerTool] method of the class).
        /// </summary>
        public static IEnumerable<global::ModelContextProtocol.Server.McpServerTool> BuildTools(bool allowWrite)
        {
            return typeof(McpServer)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.GetCustomAttribute<global::ModelContextProtocol.Server.McpServerToolAttribute>() != null)
                .Where(m => allowWrite || m.GetCustomAttribute<WriteToolAttribute>() == null)
                // ArgumentCheck last: it records the schema as the client finally sees it.
                .Select(m => ArgumentCheck.Apply(m, ToolDefaults.Apply(m, PortalSelection.Apply(m, global::ModelContextProtocol.Server.McpServerTool.Create(m)))))
                .ToList();
        }

        /// <summary>
        /// The part of the server instructions about the preset arguments. With '--export-root' the
        /// export folder is not fixed but chosen once per session through TiaConnect.
        /// </summary>
        public static string FixedArgumentsInstructions()
        {
            var root = ToolDefaults.ExportRoot;
            var folderArguments = new[] { ToolDefaults.ExportPath, ToolDefaults.ImportPath };
            var fixedNames = ToolDefaults.Forced
                .Where(k => root == null || !folderArguments.Contains(k))
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToList();

            var text = fixedNames.Count > 0
                ? " The server configuration fixes " + string.Join(", ", fixedNames) +
                  ": they are not arguments of the tools, are never asked for and cannot be overridden" +
                  (root == null ? ", so do not invent other folders" : string.Empty) + ". 'GetState' shows the values."
                : string.Empty;

            if (root != null)
            {
                var start = ToolDefaults.CurrentExportPath;

                text += $" The export and import folder is chosen once per session, below '{root}': pass it as '{ToolDefaults.ExportFolder}' " +
                        "to 'TiaConnect' (relative to that folder or absolute) - the folder the user or the task names; if none is named, ask the user. " +
                        "It then applies to every tool: 'exportPath' and 'importPath' are not tool arguments. Call 'TiaConnect' with another " +
                        $"'{ToolDefaults.ExportFolder}' to switch." +
                        (start != null ? $" Until one is chosen '{start}' is used." : string.Empty);
            }

            return text;
        }

        public static async Task RunStdioHost(CliOptions? options)
        {
            var builder = Host.CreateEmptyApplicationBuilder(settings: null);
            if (builder != null)
            {
                if (options != null && options.Logging != null)
                {
                    switch (options.Logging)
                    {
                        case 1:
                            // ATTENTION: For STDIO, logs must go to stderr!
                            builder.Logging.AddConsole(options =>
                            {
                                options.LogToStandardErrorThreshold = LogLevel.Trace;
                            });
                            break;

                        case 2:
                            // Visual Studio Debug Output / Sysinternals.DebugView
                            builder.Logging.AddDebug();
                            builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
                            builder.Logging.AddFilter("ModelContextProtocol", LogLevel.Information);
                            builder.Logging.AddFilter("TiaMcpServer", LogLevel.Debug);

                            // Log Level for Debug Output
                            builder.Logging.SetMinimumLevel(LogLevel.Debug);
                            break;

                        case 3:
                            // Windows Event Log
                            builder.Logging.AddEventLog();
                            break;

                        default:
                            // no logging
                            break;
                    }
                }

                builder.Services
                    .AddMcpServer(serverOptions =>
                    {
                        serverOptions.ServerInfo = new global::ModelContextProtocol.Protocol.Implementation
                        {
                            Name = "TiaMcpServer",
                            Title = "TIA Portal MCP Server",
                            Version = TiaMcpServer.Siemens.Diagnostics.ServerVersion
                        };

                        serverOptions.ServerInstructions =
                            "Exposes Siemens TIA Portal via Openness. Start with 'TiaConnect' (see below); TIA Portal may show an " +
                            "'Openness access' dialog for this server the first time, which the user confirms in TIA Portal. Use 'GetProjectTree' or 'GetSoftwareTree' to " +
                            "discover the path strings that the other tools expect. Export and import tools operate on " +
                            "the local file system of the machine running this server. Every request is independent: " +
                            "when more than one TIA Portal instance is running, call 'GetPortals' and pass the chosen " +
                            "'portalId' to 'Connect' and to every other tool. When a response has a 'Report' field " +
                            "(pull, push, hardware and compile tools), show it to the user verbatim as markdown tables, " +
                            "in full, before any comment: never shorten it, merge rows or leave rows out." +
                            FixedArgumentsInstructions() +
                            " Always work on the project that is open in TIA Portal at the time of the call: to connect, call 'TiaConnect' " +
                            "WITHOUT 'projectpath'. It attaches to TIA Portal and uses the open project as it is, so do not call 'OpenProject' " +
                            "and do not pass a project path from memory, a guide or the configuration unless the user explicitly asks for another project." +
                            (WritePolicy.AllowWrite
                                ? " Write mode is enabled: tools that create, rename or delete project objects are " +
                                  "available. Their changes stay in memory until 'SaveProject' (or 'SaveSession')."
                                : string.Empty);
                    })
                    .WithStdioServerTransport()
                    .WithRequestFilters(filters =>
                    {
                        // First = outermost: sees the arguments as sent (with 'portalId') and every exception.
                        filters.AddCallToolFilter(ArgumentCheck.Filter);
                        filters.AddCallToolFilter(PortalSelection.Filter);
                        filters.AddCallToolFilter(ToolDefaults.Filter);
                        filters.AddListToolsFilter(ToolOrdering.Filter);
                        filters.AddGetPromptFilter(PromptArguments.Filter);
                        filters.AddListPromptsFilter(PromptArguments.ListFilter);
                    })
                    .WithTools(BuildTools(WritePolicy.AllowWrite))
                    .WithPrompts((IEnumerable<Type>)new[] { typeof(McpPrompts) });

                // Register the Portal service for dependency injection
                builder.Services.AddSingleton<Portal>();

                var host = builder.Build();

                // Set the service provider for the MCP server, to retrieve Portal with injected logger
                McpServer.SetServiceProvider(host.Services);

                // Set the logger for the MCP server
                McpServer.Logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("McpServer");

                // log a bit of information about the server start
                if (options != null && options.Logging != null && options.Logging > 0)
                {
                    var logger = host.Services.GetRequiredService<ILogger<Program>>();

                    logger.LogInformation($"=== TIA Portal MCP Server '{DateTime.Now.ToShortTimeString()}' ===");

                    switch (options.Logging)
                    {
                        case 1:
                            logger.LogInformation("Logging to stderr");
                            break;
                        case 2:
                            logger.LogInformation("Logging to debug output");
                            break;
                        case 3:
                            logger.LogInformation("Logging to Windows event log");
                            break;
                    }
                }

                await host.RunAsync();
            }

        }
    }
}

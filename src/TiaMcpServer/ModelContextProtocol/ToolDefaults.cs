using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ModelContextProtocol;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TiaMcpServer.ModelContextProtocol
{
    /// <summary>
    /// Lets the server's command line preset the tool arguments 'softwarePath', 'exportPath',
    /// 'importPath' (follows '--export-path'), 'keepStructure' and 'withDependencies', so a client
    /// configures them once (the "args" of its MCP server entry) and the model can neither forget nor
    /// change them. '--project-path' is not one of them: it is only the fallback project of
    /// TiaConnect/OpenTiaProject when nothing is open in TIA Portal (see Configure).
    ///
    /// Callers: Program.cs (Configure at startup, Apply for each registered tool, Filter as the
    /// call-tool filter) and McpServer.GetState (Presets). Affected API: for every tool that
    /// declares a preset argument, the argument is removed from the tool schema and every call
    /// gets the preset, whatever it sent. Every preset is binding. Without any preset nothing
    /// changes. Reads/writes no data files.
    ///
    /// Same shape as PortalSelection: one filter rather than a default on every tool method.
    /// Tools invoked directly (the MSTest suite) bypass it.
    ///
    /// Export folder per session ('--export-root'): a client that starts one server per agent
    /// session (PAGER) cannot put the folder of that session on the command line. With
    /// '--export-root' the agent chooses it once, as 'exportFolder' of TiaConnect (SetExportFolder),
    /// and only below that root. 'exportPath' and 'importPath' are then binding and hidden exactly
    /// like the '--export-path' preset; until a folder is chosen a call that needs them fails with
    /// a message that says how to choose one. '--export-path' next to '--export-root' is the
    /// folder used until the agent chooses another. Without '--export-root' TiaConnect does not
    /// offer 'exportFolder' and nothing changes.
    /// </summary>
    public static class ToolDefaults
    {
        public const string ProjectPath = "projectPath";
        public const string SoftwarePath = "softwarePath";
        public const string ExportPath = "exportPath";
        public const string ImportPath = "importPath";
        public const string KeepStructure = "keepStructure";
        public const string WithDependencies = "withDependencies";

        /// <summary>The TiaConnect argument that chooses the export folder of the session (only with '--export-root').</summary>
        public const string ExportFolder = "exportFolder";

        private static readonly object _gate = new object();

        /// <summary>
        /// The folder below which the agent may choose the export folder ('--export-root'), as a full
        /// path; null when the export folder is fixed by the configuration or passed per call.
        /// </summary>
        public static string? ExportRoot { get; private set; }

        /// <summary>The current export folder: the '--export-path' preset or the folder the agent chose; null when none is set.</summary>
        public static string? CurrentExportPath =>
            Presets.TryGetValue(ExportPath, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static readonly IReadOnlyDictionary<string, JsonElement> _none =
            new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string[]> _presetArguments = new(StringComparer.Ordinal);

        private static readonly ISet<string> _noneForced = new HashSet<string>(StringComparer.Ordinal);

        public static IReadOnlyDictionary<string, JsonElement> Presets { get; private set; } = _none;

        /// <summary>
        /// The preset arguments a call cannot override: every argument that has a preset
        /// ('softwarePath', 'exportPath', 'importPath' and the flags). They are hidden from the tool
        /// schema. Empty without any preset. ('--force-presets' is deprecated and changes nothing.)
        /// </summary>
        public static ISet<string> Forced { get; private set; } = _noneForced;

        public static void Configure(CliOptions options)
        {
            var presets = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

            // '--project-path' is deliberately NOT a binding preset. The tools name the argument
            // 'projectpath', so the old 'projectPath' preset never matched one - yet the server
            // instructions still announced it as fixed. Binding it would also be harmful: TiaConnect
            // and OpenTiaProject would then always open the configured project and close the one the
            // user has open in TIA Portal, discarding unsaved changes. The option keeps its real
            // meaning, a fallback when no project is open (McpServer.OpenAndDescribe reads
            // CliOptions.Current.ProjectPath).

            if (options.SoftwarePath != null)
            {
                presets[SoftwarePath] = JsonSerializer.SerializeToElement(options.SoftwarePath);
            }

            if (options.ExportPath != null)
            {
                presets[ExportPath] = JsonSerializer.SerializeToElement(options.ExportPath);
            }

            // The tools default both flags to false, so only 'true' needs a preset.
            if (options.KeepStructure)
            {
                presets[KeepStructure] = JsonSerializer.SerializeToElement(true);
            }

            if (options.WithDependencies)
            {
                presets[WithDependencies] = JsonSerializer.SerializeToElement(true);
            }

            // A folder-based import reads the tree an export wrote, so 'importPath' follows '--export-path'.
            if (options.ExportPath != null)
            {
                presets[ImportPath] = presets[ExportPath];
            }

            ExportRoot = string.IsNullOrWhiteSpace(options.ExportRoot)
                ? null
                : TrimSeparators(Path.GetFullPath(options.ExportRoot));

            Presets = presets;

            // Every preset is binding: what the configuration sets cannot be changed in the chat.
            // With '--export-root' the two folder arguments are binding before the agent has chosen
            // the folder, so they are never tool arguments and the schema stays the same all session.
            var forced = new HashSet<string>(presets.Keys, StringComparer.Ordinal);

            if (ExportRoot != null)
            {
                forced.Add(ExportPath);
                forced.Add(ImportPath);
            }

            Forced = forced.Count == 0 ? _noneForced : forced;
        }

        /// <summary>
        /// Makes <paramref name="folder"/> the export and import folder of this session (TiaConnect
        /// 'exportFolder'). A relative folder is taken below '--export-root', an absolute one must lie
        /// below it. Returns the full path. Only checks and records the path; the caller creates the
        /// folder. Throws McpException without '--export-root' or for a folder outside the root.
        /// </summary>
        public static string SetExportFolder(string folder)
        {
            var root = ExportRoot ?? throw new McpException(
                $"'{ExportFolder}' is not available: the server was not started with '--export-root', so the export folder is fixed by its configuration (see 'GetState').");

            var full = ResolveBelowRoot(root, folder);
            var value = JsonSerializer.SerializeToElement(full);

            lock (_gate)
            {
                var presets = Presets.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);

                presets[ExportPath] = value;
                presets[ImportPath] = value;

                Presets = presets;
            }

            return full;
        }

        /// <summary>
        /// The full path of <paramref name="folder"/> (relative to <paramref name="root"/> or absolute),
        /// or an McpException when it is blank or does not lie in or below the root. '..' is resolved
        /// before the check, so it cannot leave the root.
        /// </summary>
        public static string ResolveBelowRoot(string root, string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                throw new McpException($"'{ExportFolder}' is empty: pass a folder below '{root}' (relative to it or absolute).");
            }

            var rootFull = TrimSeparators(Path.GetFullPath(root));
            string full;

            try
            {
                full = TrimSeparators(Path.GetFullPath(Path.IsPathRooted(folder) ? folder : Path.Combine(rootFull, folder)));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                throw new McpException($"'{ExportFolder}' '{folder}' is not a valid folder path: {ex.Message}", ex);
            }

            var prefix = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? rootFull
                : rootFull + Path.DirectorySeparatorChar;
            var inside = string.Equals(full, rootFull, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

            if (!inside)
            {
                throw new McpException(
                    $"'{ExportFolder}' '{folder}' lies outside '{rootFull}', the only place the server configuration ('--export-root') allows. Pass a folder below it, relative or absolute.");
            }

            return full;
        }

        /// <summary>The message of a call that needs the export folder before the agent has chosen one.</summary>
        public static string MissingExportFolderMessage =>
            $"No export folder is set for this session yet. Call 'TiaConnect' with '{ExportFolder}': the folder the user or the task names, " +
            $"below '{ExportRoot}' (relative to it or absolute). If none is named, ask the user. Then call this tool again.";

        private static string TrimSeparators(string path)
        {
            // Keep the separator of a drive root ("C:\"), which is part of the path
            var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            return trimmed.EndsWith(":", StringComparison.Ordinal) ? trimmed + Path.DirectorySeparatorChar : trimmed;
        }

        public static McpServerTool Apply(MethodInfo method, McpServerTool tool)
        {
            var names = method.GetParameters()
                .Select(p => p.Name!)
                .Where(Forced.Contains)
                .ToArray();

            // 'exportFolder' (TiaConnect) only exists with '--export-root'
            var hidden = ExportRoot == null && method.GetParameters().Any(p => p.Name == ExportFolder)
                ? names.Append(ExportFolder).ToArray()
                : names;

            if (hidden.Length == 0)
            {
                return tool;
            }

            var schema = JsonNode.Parse(tool.ProtocolTool.InputSchema.GetRawText()) as JsonObject;

            if (schema == null)
            {
                return tool;
            }

            if (schema["required"] is JsonArray required)
            {
                foreach (var item in required.Where(n => n != null && hidden.Contains(n.GetValue<string>())).ToList())
                {
                    required.Remove(item);
                }

                if (required.Count == 0)
                {
                    schema.Remove("required");
                }
            }

            if (schema["properties"] is JsonObject properties)
            {
                // Every preset is binding, so the argument is not offered at all
                foreach (var name in hidden)
                {
                    properties.Remove(name);
                }
            }

            using (var document = JsonDocument.Parse(schema.ToJsonString()))
            {
                tool.ProtocolTool.InputSchema = document.RootElement.Clone();
            }

            if (names.Length == 0)
            {
                return tool;
            }

            lock (_presetArguments)
            {
                _presetArguments[tool.ProtocolTool.Name] = names;
            }

            return tool;
        }

        public static McpRequestFilter<CallToolRequestParams, CallToolResult> Filter =>
            next => (context, cancellationToken) =>
            {
                var name = context.Params?.Name;

                string[]? names = null;
                lock (_presetArguments)
                {
                    if (name != null)
                    {
                        _presetArguments.TryGetValue(name, out names);
                    }
                }

                if (names != null)
                {
                    var arguments = context.Params!.Arguments ?? new Dictionary<string, JsonElement>();
                    var presets = Presets;

                    // '--export-root' before the agent chose the folder: say how to choose it
                    // instead of running the tool without one.
                    if (names.Any(n => Forced.Contains(n) && !presets.ContainsKey(n)))
                    {
                        throw new McpException(MissingExportFolderMessage);
                    }

                    FillMissing(arguments, names, presets, Forced);
                    context.Params.Arguments = arguments;
                }

                return next(context, cancellationToken);
            };

        /// <summary>
        /// Adds the preset of each named argument that the call omitted or sent as null or blank.
        /// A value the caller did send is never replaced, except for the forced arguments, which
        /// always take the preset.
        /// </summary>
        public static void FillMissing(
            IDictionary<string, JsonElement> arguments,
            IEnumerable<string> names,
            IReadOnlyDictionary<string, JsonElement> presets,
            ISet<string>? forced = null)
        {
            foreach (var name in names)
            {
                if (!presets.TryGetValue(name, out var preset))
                {
                    continue;
                }

                // A forced argument takes the preset whatever the call sent
                if (forced != null && forced.Contains(name))
                {
                    arguments[name] = preset;
                    continue;
                }

                if (!arguments.TryGetValue(name, out var given) || IsOmitted(given))
                {
                    arguments[name] = preset;
                }
            }
        }

        /// <summary>
        /// True for a value that counts as "not given": null, undefined, or a blank string (models
        /// often send "" instead of leaving the argument out).
        /// </summary>
        public static bool IsOmitted(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => true,
                JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()),
                _ => false
            };
        }
    }
}

using ModelContextProtocol;
using System;
using System.Collections.Generic;
using System.IO;
using TiaMcpServer.Git;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    /// <summary>
    /// Chooses and prepares the export folder of a session when the server runs with
    /// '--export-root' (the 'exportFolder' argument of TiaConnect).
    ///
    /// Callers: McpServer.TiaConnect; Test8ToolDefaults. Affected API: none existing - TiaConnect
    /// gains the optional 'exportFolder', which only exists with '--export-root'. File I/O: creates
    /// the folder, creates or completes '&lt;folder&gt;/tia.json' (never overwrites a value) and runs
    /// 'git init' in it unless it already lies in a git working tree.
    ///
    /// Why the preparation: a new folder would otherwise lack what pull and push expect -
    /// tia.json with the export formats, and the git repository in which TiaPush looks up the
    /// changed files. A missing git is a note, not an error, because pulls work without it.
    /// </summary>
    public static class ExportFolder
    {
        /// <summary>
        /// Makes <paramref name="exportFolder"/> (relative to '--export-root' or absolute below it) the
        /// export and import folder of the session, after preparing it. Returns what was done. Throws
        /// McpException without '--export-root', for a folder outside the root, or when the folder
        /// or tia.json cannot be written; the previous folder then stays in effect.
        /// </summary>
        public static List<string> Choose(string exportFolder)
        {
            var root = ToolDefaults.ExportRoot ?? throw new McpException(
                $"'{ToolDefaults.ExportFolder}' is not available: the server was not started with '--export-root', so the export folder is fixed by its configuration (see 'GetState').");

            var full = ToolDefaults.ResolveBelowRoot(root, exportFolder);
            var notes = Prepare(full, CliOptions.Current);

            ToolDefaults.SetExportFolder(full);

            return notes;
        }

        /// <summary>Creates the folder, tia.json and the git repository where they are missing; returns what was done.</summary>
        public static List<string> Prepare(string full, CliOptions options)
        {
            var notes = new List<string>();

            try
            {
                if (!Directory.Exists(full))
                {
                    Directory.CreateDirectory(full);
                    notes.Add($"Folder '{full}' created.");
                }

                var init = ExportFormatSettings.Init(full, new Dictionary<string, string>
                {
                    [ExportFormats.ArgsProjectPathKey] = string.Empty,
                    [ExportFormats.ArgsSoftwarePathKey] = options.SoftwarePath ?? string.Empty,
                    [ExportFormats.ArgsExportPathKey] = full,
                    [ExportFormats.ArgsKeepStructureKey] = options.KeepStructure ? "true" : string.Empty,
                    [ExportFormats.ArgsWithUserInterfaceKey] = string.Empty
                });

                if (init.Created)
                {
                    notes.Add($"'{init.File}' created with the export formats TIA Portal offers for a new workspace.");
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is PortalException)
            {
                throw new McpException($"The export folder '{full}' cannot be prepared: {ex.Message}", ex);
            }

            try
            {
                if (GitRepo.TryGetRepositoryRoot(full) == null)
                {
                    GitRepo.Run(full, "init");
                    notes.Add("git repository created ('TiaPush' finds the changed files with git).");
                }
            }
            catch (GitException ex)
            {
                notes.Add($"No git repository: {ex.Message} 'TiaPull' works without it; 'TiaPush' and 'ImportPlcProgramChanges' need git in PATH.");
            }

            return notes;
        }
    }
}

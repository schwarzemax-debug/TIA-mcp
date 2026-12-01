using ModelContextProtocol;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TiaMcpServer.ModelContextProtocol;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.Test
{
    /// <summary>
    /// Tests for the command line presets of 'softwarePath', 'exportPath' and 'keepStructure'.
    /// These tests do not connect to TIA Portal and do not open a project.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class Test8ToolDefaults
    {
        private const string ExportTool = "ExportBlocks";

        [TestInitialize]
        public void ClassInit()
        {
            Engineering.TiaMajorVersion = Settings.TiaMajorVersion;
            Openness.Initialize(Engineering.TiaMajorVersion);
        }

        [TestCleanup]
        public void Cleanup()
        {
            ToolDefaults.Configure(new CliOptions());
        }

        [TestMethod]
        public void Test_800_ParseArgs_ReadsThePresets()
        {
            // Arrange
            var args = new[] { "--project-path", @"D:\Projects\My Plant\Plant.ap21", "--software-path", "PC-System_1/Software PLC_1", "-export-path", @"D:\My Export", "--keep-structure", "--with-dependencies" };

            // Act
            var options = CliOptions.ParseArgs(args);

            // Assert
            Assert.AreEqual(@"D:\Projects\My Plant\Plant.ap21", options.ProjectPath);
            Assert.AreEqual("PC-System_1/Software PLC_1", options.SoftwarePath);
            Assert.AreEqual(@"D:\My Export", options.ExportPath);
            Assert.AreEqual(true, options.KeepStructure);
            Assert.AreEqual(true, options.WithDependencies);
        }

        [TestMethod]
        public void Test_801_ParseArgs_FlagsAreOffWhenAbsentAndHonourAnExplicitValue()
        {
            // Act
            var absent = CliOptions.ParseArgs(new[] { "--allow-write" });
            var explicitFalse = CliOptions.ParseArgs(new[] { "--keep-structure", "false", "--with-dependencies" });

            // Assert
            Assert.IsFalse(absent.KeepStructure, "an absent flag is false, the tool default");
            Assert.IsFalse(absent.WithDependencies);
            Assert.AreEqual(false, explicitFalse.KeepStructure);
            Assert.AreEqual(true, explicitFalse.WithDependencies);
        }

        [TestMethod]
        public void Test_802_ParseArgs_ConfirmWritesIsOptInAndTrustWritesIsAcceptedWithoutEffect()
        {
            // Act
            var standard = CliOptions.ParseArgs(new[] { "--allow-write" });
            var confirm = CliOptions.ParseArgs(new[] { "--allow-write", "--confirm-writes" });
            var oldTrust = CliOptions.ParseArgs(new[] { "--allow-write", "--trust-writes", "true", "--software-path", "PLC_1" });

            // Assert
            Assert.IsFalse(standard.ConfirmWrites, "writes need no confirmation dialog by default");
            Assert.IsTrue(confirm.ConfirmWrites);
            Assert.IsFalse(oldTrust.ConfirmWrites);
            Assert.IsTrue(oldTrust.UsedDeprecatedTrustWrites);
            Assert.AreEqual("PLC_1", oldTrust.SoftwarePath, "the optional value of '--trust-writes' is consumed, the next option still parses");
        }

        [TestMethod]
        [DataRow("--preserve-path")]
        [DataRow("-preserve-path")]
        public void Test_816_ParseArgs_TheDeprecatedPreservePathStillTurnsKeepStructureOn(string oldName)
        {
            // Act
            var options = CliOptions.ParseArgs(new[] { oldName });

            // Assert
            Assert.IsTrue(options.KeepStructure);
            Assert.IsTrue(options.UsedDeprecatedPreservePath);
        }

        [TestMethod]
        public void Test_817_ParseArgs_TheDeprecatedPreservePathHonoursAnExplicitFalse()
        {
            // Act
            var options = CliOptions.ParseArgs(new[] { "--preserve-path", "false" });

            // Assert
            Assert.IsFalse(options.KeepStructure, "an older '--preserve-path false' must not read as on");
            Assert.IsTrue(options.UsedDeprecatedPreservePath, "the old name was still used, the doctor says so");
        }

        [TestMethod]
        public void Test_818_ParseArgs_NewNameDoesNotMarkTheDeprecatedNameAsUsed()
        {
            // Act
            var options = CliOptions.ParseArgs(new[] { "--keep-structure" });

            // Assert
            Assert.IsTrue(options.KeepStructure);
            Assert.IsFalse(options.UsedDeprecatedPreservePath);
        }

        [TestMethod]
        public void Test_819_ParseArgs_BothNamesTogether_EitherTrueTurnsItOn()
        {
            // Act
            var oldFalseNewTrue = CliOptions.ParseArgs(new[] { "--preserve-path", "false", "--keep-structure" });
            var newFalseOldTrue = CliOptions.ParseArgs(new[] { "--keep-structure", "false", "--preserve-path" });

            // Assert
            Assert.IsTrue(oldFalseNewTrue.KeepStructure);
            Assert.IsTrue(newFalseOldTrue.KeepStructure);
        }

        [TestMethod]
        public void Test_820_Describe_ListsKeepStructureAndTheDeprecatedNameForTheDoctor()
        {
            // Arrange
            var fresh = CliOptions.ParseArgs(new[] { "--keep-structure" }).Describe().ToDictionary(p => p.Key, p => p.Value);
            var old = CliOptions.ParseArgs(new[] { "--preserve-path" }).Describe().ToDictionary(p => p.Key, p => p.Value);
            const string deprecated = "--preserve-path (deprecated, use --keep-structure)";

            // Assert
            Assert.AreEqual("true", fresh["--keep-structure"]);
            Assert.AreEqual("not used", fresh[deprecated], "the deprecated name is always listed so users learn it");
            Assert.AreEqual("true", old["--keep-structure"]);
            Assert.AreEqual("used", old[deprecated]);
            Assert.IsFalse(fresh.ContainsKey("--preserve-path"), "the plain old name is only shown as deprecated");
        }

        [TestMethod]
        public void Test_802_FillMissing_UsesThePresetOnlyForOmittedOrNullArguments()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export"),
                [ToolDefaults.KeepStructure] = JsonSerializer.SerializeToElement(true)
            };
            var arguments = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_2"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement((string?)null)
            };

            // Act
            ToolDefaults.FillMissing(arguments, presets.Keys, presets);

            // Assert
            Assert.AreEqual("PLC_2", arguments[ToolDefaults.SoftwarePath].GetString(), "A value from the call wins");
            Assert.AreEqual(@"D:\Export", arguments[ToolDefaults.ExportPath].GetString(), "null is treated as omitted");
            Assert.IsTrue(arguments[ToolDefaults.KeepStructure].GetBoolean());
        }

        [TestMethod]
        public void Test_803_Apply_WithPresets_DropsThemFromRequired()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1", ExportPath = @"D:\Export" });

            // Act
            var tool = Program.BuildTools(allowWrite: false).Single(t => t.ProtocolTool.Name == ExportTool);
            var required = RequiredOf(tool);

            // Assert
            CollectionAssert.DoesNotContain(required, ToolDefaults.SoftwarePath);
            CollectionAssert.DoesNotContain(required, ToolDefaults.ExportPath);
        }

        [TestMethod]
        public void Test_804_Apply_WithoutPresets_KeepsTheRequiredArguments()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions());

            // Act
            var required = RequiredOf(Program.BuildTools(allowWrite: false).Single(t => t.ProtocolTool.Name == ExportTool));

            // Assert
            CollectionAssert.Contains(required, ToolDefaults.SoftwarePath);
            CollectionAssert.Contains(required, ToolDefaults.ExportPath);
        }

        [TestMethod]
        public void Test_805_Apply_WithPresets_EveryExportToolTakesThem()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1", ExportPath = @"D:\Export" });

            // Act
            var exportTools = Program.BuildTools(allowWrite: true)
                .Where(t => t.ProtocolTool.Name.StartsWith("Export"))
                .ToList();

            // Assert
            Assert.IsTrue(exportTools.Count > 0, "no export tools found");

            foreach (var tool in exportTools)
            {
                var required = RequiredOf(tool);

                CollectionAssert.DoesNotContain(required, ToolDefaults.SoftwarePath, tool.ProtocolTool.Name);
                CollectionAssert.DoesNotContain(required, ToolDefaults.ExportPath, tool.ProtocolTool.Name);
            }
        }

        [TestMethod]
        public void Test_806_FillMissing_TreatsBlankStringsAsOmitted()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export"),
                [ToolDefaults.KeepStructure] = JsonSerializer.SerializeToElement(true)
            };
            var arguments = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("  "),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(string.Empty),
                [ToolDefaults.KeepStructure] = JsonSerializer.SerializeToElement(false)
            };

            // Act
            ToolDefaults.FillMissing(arguments, presets.Keys, presets);

            // Assert
            Assert.AreEqual("PLC_1", arguments[ToolDefaults.SoftwarePath].GetString());
            Assert.AreEqual(@"D:\Export", arguments[ToolDefaults.ExportPath].GetString());
            Assert.IsFalse(arguments[ToolDefaults.KeepStructure].GetBoolean(), "an explicit false is a value, not an omission");
        }

        [TestMethod]
        public void Test_807_MarkPresetsOptional_OnlyWithPresetsAndOnlyOnce()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export")
            };
            var prompt = new global::ModelContextProtocol.Protocol.Prompt
            {
                Name = ExportTool,
                Arguments = new List<global::ModelContextProtocol.Protocol.PromptArgument>
                {
                    new() { Name = "softwarePath", Description = "the PLC", Required = true },
                    new() { Name = "regexName", Description = "the filter", Required = true }
                }
            };

            // Act
            PromptArguments.MarkPresetsOptional(new[] { prompt }, presets);
            PromptArguments.MarkPresetsOptional(new[] { prompt }, presets);

            // Assert
            var preset = prompt.Arguments![0];
            var other = prompt.Arguments![1];

            Assert.AreEqual(false, preset.Required);
            Assert.AreEqual(1, preset.Description!.Split(new[] { "Optional: the server has a preset" }, System.StringSplitOptions.None).Length - 1, "the hint is added once");
            Assert.AreEqual(true, other.Required, "an argument without preset stays required");
            Assert.AreEqual("the filter", other.Description);
        }

        [TestMethod]
        public void Test_808_FillPresets_FillsOmittedArgumentsAsTextAndKeepsGivenOnes()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export"),
                [ToolDefaults.KeepStructure] = JsonSerializer.SerializeToElement(true)
            };
            var declared = new[] { "softwarePath", "exportPath", "regexName", "keepStructure" };
            var arguments = new Dictionary<string, JsonElement>
            {
                ["softwarePath"] = JsonSerializer.SerializeToElement("PLC_2"),
                ["exportPath"] = JsonSerializer.SerializeToElement(string.Empty)
            };

            // Act
            PromptArguments.FillPresets(arguments, declared, presets);

            // Assert
            Assert.AreEqual("PLC_2", arguments["softwarePath"].GetString(), "a given value wins");
            Assert.AreEqual(@"D:\Export", arguments["exportPath"].GetString(), "blank is treated as omitted");
            Assert.AreEqual("true", arguments["keepStructure"].GetString(), "flags reach a prompt as text");
            Assert.IsFalse(arguments.ContainsKey("regexName"), "no preset, no entry");
        }

        [TestMethod]
        public void Test_809_Apply_WithSoftwarePathPreset_NoToolOffersTheArgumentAnyMore()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1" });

            // Act
            var tools = Program.BuildTools(allowWrite: true).ToList();

            // Assert
            foreach (var name in new[] { "GetBlocks", "GetBlocksWithHierarchy", "GetTypes" })
            {
                var tool = tools.Single(t => t.ProtocolTool.Name == name);

                CollectionAssert.DoesNotContain(PropertiesOf(tool), ToolDefaults.SoftwarePath, name);
                CollectionAssert.DoesNotContain(RequiredOf(tool), ToolDefaults.SoftwarePath, name);
            }

            Assert.IsFalse(
                tools.Any(t => PropertiesOf(t).Contains(ToolDefaults.SoftwarePath)),
                "a preset is binding: the model cannot pick another software path");
        }

        [TestMethod]
        public void Test_810_ParseArgs_ForcePresetsIsDeprecatedAndOnlyRemembered()
        {
            // Act
            var forced = CliOptions.ParseArgs(new[] { "--software-path", "PLC_1", "-force-presets" });
            var explicitFalse = CliOptions.ParseArgs(new[] { "--force-presets", "false", "--export-path", @"D:\Export" });
            var absent = CliOptions.ParseArgs(new[] { "--software-path", "PLC_1" });

            // Assert
            Assert.IsTrue(forced.UsedDeprecatedForcePresets);
            Assert.AreEqual("PLC_1", forced.SoftwarePath, "the option consumes nothing else");
            Assert.IsTrue(explicitFalse.UsedDeprecatedForcePresets, "the old option was still used, the doctor says so");
            Assert.AreEqual(@"D:\Export", explicitFalse.ExportPath, "its optional true/false is consumed");
            Assert.IsFalse(absent.UsedDeprecatedForcePresets);
        }

        [TestMethod]
        public void Test_811_Configure_EveryPresetThatIsSetIsBinding()
        {
            // Act
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1", KeepStructure = true });
            var onlySoftware = ToolDefaults.Forced.OrderBy(n => n).ToList();
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1", ExportPath = @"D:\Export" });
            var withExport = ToolDefaults.Forced.OrderBy(n => n).ToList();
            ToolDefaults.Configure(new CliOptions());
            var none = ToolDefaults.Forced.ToList();

            // Assert
            CollectionAssert.AreEqual(new[] { ToolDefaults.KeepStructure, ToolDefaults.SoftwarePath }, onlySoftware, "no --force-presets needed");
            CollectionAssert.AreEqual(
                new[] { ToolDefaults.ExportPath, ToolDefaults.ImportPath, ToolDefaults.SoftwarePath }, withExport,
                "importPath follows the export path");
            Assert.AreEqual(0, none.Count, "without presets nothing is fixed");
        }

        [TestMethod]
        public void Test_821_Configure_ImportPathFollowsTheExportPathAndNeverStandsAlone()
        {
            // Act
            ToolDefaults.Configure(new CliOptions { ExportPath = @"D:\Export" });
            var withExport = ToolDefaults.Presets[ToolDefaults.ImportPath].GetString();
            ToolDefaults.Configure(new CliOptions { SoftwarePath = "PLC_1" });
            var withoutExport = ToolDefaults.Presets.ContainsKey(ToolDefaults.ImportPath);

            // Assert
            Assert.AreEqual(@"D:\Export", withExport);
            Assert.IsFalse(withoutExport, "no export path, no importPath preset");
        }

        [TestMethod]
        public void Test_822_Apply_WithExportPath_ImportToolsDoNotOfferImportPath()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { ExportPath = @"D:\Export", SoftwarePath = "PLC_1" });

            // Act
            var tools = Program.BuildTools(allowWrite: true).ToList();

            // Assert
            foreach (var name in new[] { "OverwritePlcProgram", "ImportHardware" })
            {
                var tool = tools.Single(t => t.ProtocolTool.Name == name);

                CollectionAssert.DoesNotContain(PropertiesOf(tool), ToolDefaults.ImportPath, name);
                CollectionAssert.DoesNotContain(PropertiesOf(tool), ToolDefaults.ExportPath, name);
            }
        }

        [TestMethod]
        public void Test_823_Describe_ListsTheDeprecatedForcePresetsForTheDoctor()
        {
            // Arrange
            const string key = "--force-presets (deprecated, presets are always binding)";
            var used = CliOptions.ParseArgs(new[] { "--force-presets" }).Describe().ToDictionary(p => p.Key, p => p.Value);
            var notUsed = new CliOptions().Describe().ToDictionary(p => p.Key, p => p.Value);

            // Assert
            Assert.AreEqual("used", used[key]);
            Assert.AreEqual("not used", notUsed[key], "always listed, so users learn it");
            Assert.IsFalse(notUsed.ContainsKey("--force-presets"));
        }

        [TestMethod]
        public void Test_824_RenameLegacyArguments_MovesProjectPathToPathOnlyWhenPathIsDeclaredAndEmpty()
        {
            // Arrange
            var declaredNew = new[] { "path", "portalId" };
            var declaredOld = new[] { "projectPath" };
            var legacy = new Dictionary<string, JsonElement> { ["projectPath"] = JsonSerializer.SerializeToElement(@"D:\Plant.ap21") };
            var both = new Dictionary<string, JsonElement>
            {
                ["projectPath"] = JsonSerializer.SerializeToElement(@"D:\Old.ap21"),
                ["path"] = JsonSerializer.SerializeToElement(@"D:\New.ap21")
            };
            var untouched = new Dictionary<string, JsonElement> { ["projectPath"] = JsonSerializer.SerializeToElement("x") };

            // Act
            PromptArguments.RenameLegacyArguments(legacy, declaredNew);
            PromptArguments.RenameLegacyArguments(both, declaredNew);
            PromptArguments.RenameLegacyArguments(untouched, declaredOld);

            // Assert
            Assert.AreEqual(@"D:\Plant.ap21", legacy["path"].GetString());
            Assert.IsFalse(legacy.ContainsKey("projectPath"));
            Assert.AreEqual(@"D:\New.ap21", both["path"].GetString(), "a given 'path' wins");
            Assert.IsTrue(untouched.ContainsKey("projectPath"), "a prompt that still declares projectPath is left alone");
        }

        // '--project-path' is not a binding preset (only the fallback project of TiaConnect), see ToolDefaults.Configure.
        private static readonly string[] PresetKeys =
        {
            ToolDefaults.SoftwarePath, ToolDefaults.ExportPath, ToolDefaults.ImportPath,
            ToolDefaults.KeepStructure, ToolDefaults.WithDependencies
        };

        [TestMethod]
        public void Test_825_EveryCliOption_ReachesEveryToolParameterOfTheSameName()
        {
            // Arrange: every option of the server configuration that maps to a tool argument
            ToolDefaults.Configure(CliOptions.ParseArgs(new[]
            {
                "--project-path", @"D:\Plant\Plant.ap21", "--software-path", "PLC_1", "--export-path", @"D:\Export",
                "--keep-structure", "--with-dependencies"
            }));
            var tools = Program.BuildTools(allowWrite: true).ToDictionary(t => t.ProtocolTool.Name);
            var covered = new HashSet<string>();
            var problems = new List<string>();

            // Act
            foreach (var method in typeof(McpServer).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                var attribute = (global::ModelContextProtocol.Server.McpServerToolAttribute?)System.Attribute.GetCustomAttribute(
                    method, typeof(global::ModelContextProtocol.Server.McpServerToolAttribute));

                if (attribute == null || !tools.TryGetValue(attribute.Name ?? method.Name, out var tool))
                {
                    continue;
                }

                foreach (var parameter in method.GetParameters().Where(p => PresetKeys.Contains(p.Name!)))
                {
                    covered.Add(parameter.Name!);

                    if (PropertiesOf(tool).Contains(parameter.Name!))
                    {
                        problems.Add($"{tool.ProtocolTool.Name}: '{parameter.Name}' is still offered although the configuration sets it");
                    }
                }
            }

            // Assert
            Assert.AreEqual(0, problems.Count, string.Join(System.Environment.NewLine, problems));
            CollectionAssert.AreEquivalent(PresetKeys, covered.ToList(), "every preset must reach at least one tool, and every tool parameter that carries one");
        }

        [TestMethod]
        public void Test_826_EveryPrompt_PassesAConfiguredValueUnderADeclaredArgumentOfTheSameName()
        {
            // Arrange: presets are filled into a prompt by the name of its declared arguments
            var problems = new List<string>();

            foreach (var method in typeof(McpPrompts).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (System.Attribute.GetCustomAttribute(method, typeof(global::ModelContextProtocol.Server.McpServerPromptAttribute)) == null)
                {
                    continue;
                }

                var declared = method.GetParameters().Select(p => p.Name!).ToList();
                var body = (string)method.Invoke(null, declared.Select(n => (object)("v_" + n)).ToArray())!;
                var lines = body.Replace("\r", string.Empty).Split('\n');
                var use = System.Array.FindLastIndex(lines, l => l.StartsWith("Use the ", System.StringComparison.Ordinal));

                if (use < 0)
                {
                    continue;
                }

                // Act: the 'name: value' lines under 'Use the <tool> tool' are the arguments the model passes on
                foreach (var line in lines.Skip(use + 1))
                {
                    var match = System.Text.RegularExpressions.Regex.Match(line, @"^- (\w+): (.*)$");

                    if (!match.Success || !PresetKeys.Contains(match.Groups[1].Value))
                    {
                        continue;
                    }

                    var name = match.Groups[1].Value;
                    var isFlag = name == ToolDefaults.KeepStructure || name == ToolDefaults.WithDependencies;

                    // Assert
                    if (!declared.Contains(name))
                    {
                        problems.Add($"{method.Name}: passes '{name}' but declares no argument of that name, so the preset cannot fill it");
                    }
                    else if (!isFlag && match.Groups[2].Value != "v_" + name)
                    {
                        problems.Add($"{method.Name}: '{name}' is filled from another argument ('{match.Groups[2].Value}')");
                    }
                }
            }

            Assert.AreEqual(0, problems.Count, string.Join(System.Environment.NewLine, problems));
        }

        [TestMethod]
        public void Test_812_Apply_WithPresets_HidesThemFromTheSchema()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions
            {
                ProjectPath = @"D:\Plant.ap21",
                SoftwarePath = "PLC_1",
                ExportPath = @"D:\Export",
                KeepStructure = true
            });

            // Act
            var tools = Program.BuildTools(allowWrite: true).ToList();

            // Assert
            foreach (var name in new[] { "GetBlocks", "GetTypes", "OpenProject", ExportTool })
            {
                var tool = tools.Single(t => t.ProtocolTool.Name == name);

                foreach (var forced in ToolDefaults.Forced)
                {
                    CollectionAssert.DoesNotContain(PropertiesOf(tool), forced, name);
                    CollectionAssert.DoesNotContain(RequiredOf(tool), forced, name);
                }
            }

            CollectionAssert.Contains(PropertiesOf(tools.Single(t => t.ProtocolTool.Name == ExportTool)), "regexName");
        }

        [TestMethod]
        public void Test_813_Apply_WithoutPresets_KeepsTheArgumentsInTheSchema()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions());

            // Act
            var properties = PropertiesOf(Program.BuildTools(allowWrite: false).Single(t => t.ProtocolTool.Name == ExportTool));

            // Assert
            CollectionAssert.Contains(properties, ToolDefaults.SoftwarePath);
            CollectionAssert.Contains(properties, ToolDefaults.ExportPath);
        }

        [TestMethod]
        public void Test_814_FillMissing_ForcedArgumentsAlwaysTakeThePreset()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export")
            };
            var forced = new HashSet<string> { ToolDefaults.ExportPath };
            var arguments = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_2"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"C:\Elsewhere")
            };

            // Act
            ToolDefaults.FillMissing(arguments, presets.Keys, presets, forced);

            // Assert
            Assert.AreEqual(@"D:\Export", arguments[ToolDefaults.ExportPath].GetString(), "a forced preset replaces the sent value");
            Assert.AreEqual("PLC_2", arguments[ToolDefaults.SoftwarePath].GetString(), "an unforced preset keeps the sent value");
        }

        [TestMethod]
        public void Test_815_Prompts_ForcedArgumentsAreHiddenAndOverwritten()
        {
            // Arrange
            var presets = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.SoftwarePath] = JsonSerializer.SerializeToElement("PLC_1"),
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"D:\Export")
            };
            var forced = new HashSet<string> { ToolDefaults.SoftwarePath, ToolDefaults.ExportPath };
            var prompt = new global::ModelContextProtocol.Protocol.Prompt
            {
                Name = ExportTool,
                Arguments = new List<global::ModelContextProtocol.Protocol.PromptArgument>
                {
                    new() { Name = "softwarePath", Required = true },
                    new() { Name = "exportPath", Required = true },
                    new() { Name = "regexName", Required = false }
                }
            };
            var arguments = new Dictionary<string, JsonElement>
            {
                ["softwarePath"] = JsonSerializer.SerializeToElement("Other")
            };

            // Act
            PromptArguments.MarkPresetsOptional(new[] { prompt }, presets, forced);
            PromptArguments.FillPresets(arguments, new[] { "softwarePath", "exportPath", "regexName" }, presets, forced);

            // Assert
            CollectionAssert.AreEqual(new[] { "regexName" }, prompt.Arguments!.Select(a => a.Name).ToList());
            Assert.AreEqual("PLC_1", arguments["softwarePath"].GetString(), "the forced preset replaces the typed value");
            Assert.AreEqual(@"D:\Export", arguments["exportPath"].GetString());
        }

        [TestMethod]
        public void Test_827_ParseArgs_ReadsTheExportRootAndTheDoctorListsIt()
        {
            // Act
            var options = CliOptions.ParseArgs(new[] { "--export-root", @"D:\Tia Exports" });
            var described = options.Describe().ToDictionary(p => p.Key, p => p.Value);
            var notSet = new CliOptions().Describe().ToDictionary(p => p.Key, p => p.Value);

            // Assert
            Assert.AreEqual(@"D:\Tia Exports", options.ExportRoot);
            Assert.AreEqual(@"D:\Tia Exports", described["--export-root"]);
            Assert.AreEqual("(not set)", notSet["--export-root"]);
        }

        [TestMethod]
        public void Test_828_ExportRoot_HidesTheFolderArgumentsAndTiaConnectOffersExportFolder()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { ExportRoot = @"D:\Exports", SoftwarePath = "PLC_1" });

            // Act
            var tools = Program.BuildTools(allowWrite: true).ToList();

            // Assert
            Assert.IsFalse(ToolDefaults.Presets.ContainsKey(ToolDefaults.ExportPath), "no folder before the agent chooses one");
            Assert.IsNull(ToolDefaults.CurrentExportPath);
            CollectionAssert.IsSubsetOf(new[] { ToolDefaults.ExportPath, ToolDefaults.ImportPath }, ToolDefaults.Forced.ToList());

            foreach (var name in new[] { ExportTool, "TiaPull", "TiaPush", "OverwritePlcProgram", "ImportHardware" })
            {
                var tool = tools.Single(t => t.ProtocolTool.Name == name);

                CollectionAssert.DoesNotContain(PropertiesOf(tool), ToolDefaults.ExportPath, name);
                CollectionAssert.DoesNotContain(PropertiesOf(tool), ToolDefaults.ImportPath, name);
                CollectionAssert.DoesNotContain(RequiredOf(tool), ToolDefaults.ExportPath, name);
            }

            Assert.IsTrue(ArgumentCheck.Registered(ExportTool)!.Accepted.Contains(ToolDefaults.ExportPath),
                "a call that still sends it reaches the preset filter, which says how to choose the folder");
            CollectionAssert.Contains(PropertiesOf(tools.Single(t => t.ProtocolTool.Name == "TiaConnect")), ToolDefaults.ExportFolder);
        }

        [TestMethod]
        public void Test_829_WithoutExportRoot_TiaConnectDoesNotOfferExportFolder()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { ExportPath = @"D:\Export" });

            // Act
            var tiaConnect = Program.BuildTools(allowWrite: false).Single(t => t.ProtocolTool.Name == "TiaConnect");

            // Assert
            CollectionAssert.DoesNotContain(PropertiesOf(tiaConnect), ToolDefaults.ExportFolder);
            Assert.IsFalse(ArgumentCheck.Registered("TiaConnect")!.Accepted.Contains(ToolDefaults.ExportFolder), "a call that sends it is rejected as unknown");
            Assert.ThrowsExactly<McpException>(() => ExportFolder.Choose("Anlage1"));
            Assert.AreEqual(@"D:\Export", ToolDefaults.CurrentExportPath, "the configured folder stays");
        }

        [TestMethod]
        public void Test_830_ResolveBelowRoot_AcceptsOnlyFoldersInsideTheRoot()
        {
            // Arrange
            const string root = @"D:\Exports";

            // Act / Assert
            Assert.AreEqual(@"D:\Exports\Anlage1", ToolDefaults.ResolveBelowRoot(root, "Anlage1"));
            Assert.AreEqual(@"D:\Exports\Anlage1\PLC", ToolDefaults.ResolveBelowRoot(root + @"\", @"Anlage1/PLC\"));
            Assert.AreEqual(@"D:\Exports\Anlage2", ToolDefaults.ResolveBelowRoot(root, @"d:\exports\Anlage2"), ignoreCase: true);
            Assert.AreEqual(root, ToolDefaults.ResolveBelowRoot(root, "."), "the root itself is allowed");
            Assert.AreEqual(@"D:\Anlage", ToolDefaults.ResolveBelowRoot(@"D:\", "Anlage"), "a drive as root");

            foreach (var outside in new[] { @"..\Elsewhere", @"Anlage1\..\..\Elsewhere", @"D:\Exports2", @"C:\Windows", string.Empty, "   " })
            {
                var folder = outside;

                Assert.ThrowsExactly<McpException>(() => { ToolDefaults.ResolveBelowRoot(root, folder); }, "'" + folder + "'");
            }
        }

        [TestMethod]
        public void Test_831_SetExportFolder_MakesItTheBindingExportAndImportPath()
        {
            // Arrange
            ToolDefaults.Configure(new CliOptions { ExportRoot = @"D:\Exports", ExportPath = @"D:\Exports\Start", SoftwarePath = "PLC_1" });
            var before = ToolDefaults.CurrentExportPath;
            var arguments = new Dictionary<string, JsonElement>
            {
                [ToolDefaults.ExportPath] = JsonSerializer.SerializeToElement(@"C:\Elsewhere")
            };

            // Act
            var full = ToolDefaults.SetExportFolder("Anlage1");
            ToolDefaults.FillMissing(arguments, new[] { ToolDefaults.ExportPath }, ToolDefaults.Presets, ToolDefaults.Forced);

            // Assert
            Assert.AreEqual(@"D:\Exports\Start", before, "'--export-path' is the folder until the agent chooses one");
            Assert.AreEqual(@"D:\Exports\Anlage1", full);
            Assert.AreEqual(full, ToolDefaults.Presets[ToolDefaults.ExportPath].GetString());
            Assert.AreEqual(full, ToolDefaults.Presets[ToolDefaults.ImportPath].GetString(), "a push reads what a pull wrote");
            Assert.AreEqual("PLC_1", ToolDefaults.Presets[ToolDefaults.SoftwarePath].GetString(), "the other presets stay");
            Assert.AreEqual(full, arguments[ToolDefaults.ExportPath].GetString(), "a call cannot pick another folder");
        }

        [TestMethod]
        public void Test_832_ExportFolderChoose_PreparesANewFolderAndLeavesAnExistingOneAlone()
        {
            // Arrange
            var root = Path.Combine(Path.GetTempPath(), "TiaMcpExportRoot_" + Guid.NewGuid().ToString("N"));
            var folder = Path.Combine(root, "Anlage1");

            try
            {
                ToolDefaults.Configure(new CliOptions { ExportRoot = root });

                // Act
                var first = ExportFolder.Choose("Anlage1");
                var second = ExportFolder.Choose(folder);

                // Assert
                Assert.AreEqual(folder, ToolDefaults.CurrentExportPath);
                Assert.IsTrue(File.Exists(Path.Combine(folder, "tia.json")), string.Join(" | ", first));
                Assert.IsTrue(Directory.Exists(Path.Combine(folder, ".git")) || first.Any(n => n.StartsWith("No git repository", StringComparison.Ordinal)),
                    string.Join(" | ", first));
                Assert.IsTrue(first.Count >= 2, string.Join(" | ", first));
                Assert.AreEqual(0, second.Count, "nothing to do the second time: " + string.Join(" | ", second));
            }
            finally
            {
                ToolDefaults.Configure(new CliOptions());
                DeleteDirectory(root);
            }
        }

        [TestMethod]
        public void Test_833_Instructions_WithExportRoot_SayHowToChooseTheFolderInsteadOfFixingIt()
        {
            // Act
            ToolDefaults.Configure(new CliOptions { ExportRoot = @"D:\Exports", SoftwarePath = "PLC_1" });
            var withRoot = Program.FixedArgumentsInstructions();
            ToolDefaults.Configure(new CliOptions { ExportPath = @"D:\Export", SoftwarePath = "PLC_1" });
            var fixedFolder = Program.FixedArgumentsInstructions();
            ToolDefaults.Configure(new CliOptions());
            var none = Program.FixedArgumentsInstructions();

            // Assert
            StringAssert.Contains(withRoot, "fixes softwarePath:");
            StringAssert.Contains(withRoot, "'exportFolder' to 'TiaConnect'");
            Assert.IsFalse(withRoot.Contains("fixes exportPath"), withRoot);
            StringAssert.Contains(fixedFolder, "fixes exportPath, importPath, softwarePath");
            Assert.IsFalse(fixedFolder.Contains("exportFolder"), fixedFolder);
            Assert.AreEqual(string.Empty, none);
        }

        [TestMethod]
        public void Test_834_ImportWatchTable_KeepsItsFileArgumentWithAnExportPathPreset()
        {
            // Arrange: its file argument used to be called 'importPath' and was replaced by the export folder
            ToolDefaults.Configure(new CliOptions { ExportPath = @"D:\Export", SoftwarePath = "PLC_1" });

            // Act
            var tool = Program.BuildTools(allowWrite: true).Single(t => t.ProtocolTool.Name == "ImportWatchTable");

            // Assert
            CollectionAssert.Contains(PropertiesOf(tool), "xmlFile");
            CollectionAssert.Contains(RequiredOf(tool), "xmlFile");
        }

        private static void DeleteDirectory(string directory)
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            // git writes its object files read-only
            foreach (var file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(directory, recursive: true);
        }

        private static List<string> PropertiesOf(global::ModelContextProtocol.Server.McpServerTool tool)
        {
            var schema = tool.ProtocolTool.InputSchema;

            return schema.TryGetProperty("properties", out var properties)
                ? properties.EnumerateObject().Select(p => p.Name).ToList()
                : new List<string>();
        }

        private static List<string> RequiredOf(global::ModelContextProtocol.Server.McpServerTool tool)
        {
            var schema = tool.ProtocolTool.InputSchema;

            return schema.TryGetProperty("required", out var required)
                ? required.EnumerateArray().Select(e => e.GetString()!).ToList()
                : new List<string>();
        }
    }
}

using System.IO;
using MicroLab.Hardware.Abstractions;
using MicroLab.Methods.Abstractions;
using MicroLab.Session;

namespace MicroLab.Tests;

public sealed class SessionMethodTests
{
    [Fact]
    public void SessionPersistsMetadataAndAppendOnlyEventJournal()
    {
        string parent = Helpers.TempDir();
        var workspace = SessionWorkspace.Create(parent, "Sample A", "Operator B");
        workspace.AppendEvent("note", "Microscope warmed up.");
        workspace.End();

        Assert.StartsWith(parent, workspace.Record.Folder);
        Assert.Equal("Sample A", workspace.Record.Sample);
        Assert.Equal("Operator B", workspace.Record.Operator);
        Assert.NotNull(workspace.Record.EndedAt);
        Assert.True(File.Exists(Path.Combine(workspace.Record.Folder, "session.json")));
        Assert.True(File.Exists(Path.Combine(workspace.Record.Folder, "events.jsonl")));
        Assert.Equal(3, workspace.ReadEvents().Count);
    }

    [Fact]
    public void ManualMethodRunTracksChecklistProgress()
    {
        var method = new TestMethod();
        var run = new ManualMethodRun(method);
        int changes = 0;
        run.ProgressChanged += (_, _) => changes++;

        run.SetStepCompleted("step-1", true);
        Assert.True(run.IsStepCompleted("step-1"));
        Assert.Equal(1, run.CompletedCount);
        Assert.True(run.IsCompleted);
        Assert.Equal(1, changes);
        Assert.Throws<ArgumentException>(() => run.SetStepCompleted("unknown", true));
    }

    [Fact]
    public async Task ManualHardwareAdapterDoesNotClaimToControlTheDevice()
    {
        IHardwareActionAdapter adapter = new ManualHardwareActionAdapter();
        var result = await adapter.ExecuteAsync(new HardwareActionRequest("focus", "Вручную уточните фокус."));
        Assert.Equal(HardwareActionDisposition.RequiresOperator, result.Disposition);
        Assert.Contains("Вручную", result.Message);
    }

    private sealed class TestMethod : IMicroscopeMethod
    {
        public string Id => "test.manual";
        public string Name => "Test";
        public string Summary => "Test method";
        public IReadOnlyList<MethodStepDefinition> Steps { get; } =
        [new("step-1", "Step", "Summary", ["Instruction"] )];
    }
}

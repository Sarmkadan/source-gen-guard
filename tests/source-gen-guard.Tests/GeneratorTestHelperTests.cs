namespace SourceGenGuard.Tests;

public class GeneratorTestHelperTests
{
    [Fact]
    public void GeneratorTestHelper_Runs_OnEmptySource()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(string.Empty);

        var attributes = GeneratorTestHelper.GetGeneratedSource(runResult, GuardGenerator.AttributesHintName);

        Assert.Contains("GuardedAttribute", attributes);
    }
}

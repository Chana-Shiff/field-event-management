using FieldEvents.Domain.Events;

namespace FieldEvents.Tests.Architecture;

public class DependencyRuleTests
{
    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var references = typeof(Event).Assembly.GetReferencedAssemblies().Select(a => a.Name!);

        Assert.All(references, name => Assert.StartsWith("System", name));
    }
}

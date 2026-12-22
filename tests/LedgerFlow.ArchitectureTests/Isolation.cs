using Xunit;
public class Isolation
{
    [Fact]
    public void DomainIsIndependent()
    {
        var references = System.Reflection.Assembly.Load("LedgerFlow.Domain").GetReferencedAssemblies();
        Assert.DoesNotContain(references, x => !x.Name!.StartsWith("System"));
    }
}

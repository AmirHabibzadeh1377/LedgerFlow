using LedgerFlow.Contracts;
using LedgerFlow.Api;
using Microsoft.AspNetCore.Mvc.Routing;
using System.Reflection;
using Xunit;
public class Routes
{
    public static IEnumerable<object[]> Operations => Operation.All.Keys.Select(k => new object[] { k });
    [Theory, MemberData(nameof(Operations))]
    public void Contract(string key)
    {
        var o = Operation.All[key];
        var controller = typeof(Gateway).Assembly.GetType("LedgerFlow.Api." + o.Controller + "Controller")!;
        Assert.DoesNotContain(controller.GetConstructors().SelectMany(c => c.GetParameters()), p => p.ParameterType.Namespace!.Contains("Persistence"));
        static bool DataLayer(Type type) =>
            type.Namespace?.StartsWith("Microsoft.EntityFrameworkCore")==true ||
            type.Namespace?.StartsWith("LedgerFlow.Persistence")==true ||
            type.GenericTypeArguments.Any(DataLayer);
        const BindingFlags declared=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
        foreach(var type in new[]{controller,typeof(Gateway)}){
            Assert.DoesNotContain(type.GetFields(declared),field=>DataLayer(field.FieldType));
            foreach(var method in type.GetMethods(declared)){
                Assert.False(DataLayer(method.ReturnType));
                Assert.DoesNotContain(method.GetParameters(),p=>DataLayer(p.ParameterType));
                Assert.DoesNotContain(method.GetMethodBody()?.LocalVariables??Array.Empty<LocalVariableInfo>(),v=>DataLayer(v.LocalType));
            }
        }
        var action = controller.GetMethod(key)!.GetCustomAttribute<HttpMethodAttribute>()!;
        Assert.Equal(o.Path, action.Template);
        Assert.Equal(o.Verb, action.HttpMethods.Single());
    }
}

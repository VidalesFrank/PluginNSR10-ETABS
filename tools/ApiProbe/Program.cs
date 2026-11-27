using System.Reflection;

var dll = @"C:\Program Files\Computers and Structures\ETABS 23\ETABSv1.dll";
var asm = Assembly.LoadFrom(dll);
var etabsAsm = Assembly.LoadFrom(dll);
// List PropFrame.GetNameList overloads to see if any take no propType
var propFrame = etabsAsm.GetTypes().First(t => t.Name == "cPropFrame");
foreach (var m in propFrame.GetMethods().Where(m => m.Name == "GetNameList"))
    Console.WriteLine("PropFrame.GetNameList: " + string.Join(", ",
        m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}")));
Console.WriteLine();
foreach (var name in new[] { "eFramePropType", "eAreaDesignOrientation", "eMatType", "eWallPropType", "eSlabType", "eShellType" })
{
    var t = etabsAsm.GetTypes().FirstOrDefault(x => x.Name == name);
    if (t is null) { Console.WriteLine($"-- {name} NOT FOUND --"); continue; }
    Console.WriteLine($"=== {t.FullName} ===");
    foreach (var v in Enum.GetValues(t)) Console.WriteLine($"  {v} = {(int)v}");
    Console.WriteLine();
}
return;
var want = new string[0]; var keywords = new string[0];

foreach (var type in asm.GetTypes().Where(t => want.Contains(t.Name)).OrderBy(t => t.Name))
{
    Console.WriteLine($"=== {type.FullName} ===");
    foreach (var m in type.GetMethods()
        .Where(m => keywords.Any(k => m.Name.Contains(k, StringComparison.OrdinalIgnoreCase)))
        .OrderBy(m => m.Name))
    {
        var pars = string.Join(", ", m.GetParameters().Select(p =>
            (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : "") +
            p.ParameterType.Name.TrimEnd('&') + " " + p.Name));
        Console.WriteLine($"  {m.ReturnType.Name} {m.Name}({pars})");
    }
    Console.WriteLine();
}

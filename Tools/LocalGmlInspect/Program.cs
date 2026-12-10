#nullable enable
using System.Reflection;
using System.Runtime.Loader;
using System.Collections;
var folder = @"D:\utmt";
try {
AssemblyLoadContext.Default.Resolving += (context,name) => { var path=Path.Combine(folder,name.Name+".dll");return File.Exists(path)?context.LoadFromAssemblyPath(path):null; };
var lib=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder,"UndertaleModLib.dll"));
var ua=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder,"Underanalyzer.dll"));
using var input=File.OpenRead(args[0]);
var data=lib.GetType("UndertaleModLib.UndertaleIO")!.GetMethod("Read")!.Invoke(null,new object?[]{input,null,null,false})!;
var global=Activator.CreateInstance(lib.GetType("UndertaleModLib.Decompiler.GlobalDecompileContext")!,data)!;
var codes=(IEnumerable)data.GetType().GetProperty("Code")!.GetValue(data)!;
Directory.CreateDirectory(args[1]);
foreach(var name in args.Skip(2)) {
 object? found=null;
 foreach(var code in codes) {var n=code.GetType().GetProperty("Name")!.GetValue(code)!;if(n.GetType().GetProperty("Content")!.GetValue(n)!.ToString()==name){found=code;break;}}
 if(found==null){Console.Error.WriteLine("Missing code "+name);Environment.ExitCode=1;continue;}
 var dc=Activator.CreateInstance(ua.GetType("Underanalyzer.Decompiler.DecompileContext")!,new object?[]{global,found,null})!;
 var source=(string)dc.GetType().GetMethod("DecompileToString")!.Invoke(dc,null)!;
 File.WriteAllText(Path.Combine(args[1],name+".gml"),source,System.Text.Encoding.UTF8);Console.WriteLine("Read "+name);
}
} catch(Exception error) {Console.Error.WriteLine(error.GetBaseException().Message);Environment.ExitCode=1;}

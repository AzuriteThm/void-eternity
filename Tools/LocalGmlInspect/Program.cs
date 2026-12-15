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
 if(name.StartsWith("refs-int:")) {
  var number=int.Parse(name[9..]);var hits=new HashSet<string>();
  foreach(var code in codes) {
   var instructions=code.GetType().GetProperty("Instructions")!.GetValue(code) as IEnumerable;if(instructions==null)continue;
   foreach(var instruction in instructions) {
    var type=instruction!.GetType();object? Get(string key)=>type.GetProperty(key)?.GetValue(instruction)??type.GetField(key)?.GetValue(instruction);
    var kind=Get("Kind")?.ToString()??"";var extended=Get("ExtendedKind")?.ToString()??"";if(!kind.StartsWith("Push")&&!extended.Contains("PushReference"))continue;
    if(new[]{Get("ValueInt"),Get("IntArgument"),Get("ValueShort")}.Any(v=>v is IConvertible&&(Convert.ToInt64(v)&0xffffff)==number)) {
     var n=code.GetType().GetProperty("Name")!.GetValue(code)!;hits.Add(n.GetType().GetProperty("Content")!.GetValue(n)!.ToString()!);
    }
   }
  }
  File.WriteAllLines(Path.Combine(args[1],"integer-refs.txt"),hits);Console.WriteLine("Read integer references: "+hits.Count);continue;
 }
 if(name.StartsWith("refs:")) {
  var wanted=name[5..].Split(',').ToHashSet();
  var hits=new List<object>();
  object? Read(object? value,string key)=>value?.GetType().GetProperty(key)?.GetValue(value)??value?.GetType().GetField(key)?.GetValue(value);
  string? RefName(object? value) {var target=Read(value,"Target")??value;var n=Read(target,"Name");return Read(n,"Content")?.ToString();}
  foreach(var code in codes) {
   var codeName=Read(Read(code,"Name"),"Content")?.ToString();
   if(Read(code,"Instructions") is not IEnumerable instructions)continue;
   foreach(var instruction in instructions) {
    foreach(string property in new[]{"ValueVariable","ValueFunction"}) {
     var variable=RefName(Read(instruction,property));
     if(variable!=null&&wanted.Contains(variable))hits.Add(new {code=codeName,variable,kind=Read(instruction,"Kind")?.ToString(),field=property,address=Read(instruction,"Address")?.ToString()});
    }
   }
  }
  File.WriteAllText(Path.Combine(args[1],"variable-refs.json"),System.Text.Json.JsonSerializer.Serialize(hits,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine("Read variable references: "+hits.Count);continue;
 }
 if(name.StartsWith("room:")) {
  object? Named(object? value) {var n=value?.GetType().GetProperty("Name")?.GetValue(value);return n?.GetType().GetProperty("Content")?.GetValue(n)??n?.ToString();}
  object? Describe(object? value,int depth=0) {
   if(value==null)return null;
   var type=value.GetType();
   if(type.IsPrimitive || type.IsEnum || value is string || value is decimal)return value.ToString();
   if(type.Name=="UndertaleString")return value.ToString();
   if(value is IEnumerable items && value is not string) {var rows=new List<object?>();foreach(var item in items){if(rows.Count>=2048)throw new InvalidDataException("Source collection exceeds export limit");rows.Add(Describe(item,depth+1));}return rows;}
   if(depth>5)return Named(value)??type.Name;
   if(type.Name is "UndertaleSprite" or "UndertaleGameObject" or "UndertaleCode" or "UndertaleShader")return Named(value);
   var row=new Dictionary<string,object?>();
   foreach(var prop in type.GetProperties()) {
    if(prop.GetIndexParameters().Length>0 || prop.Name is "ParentRoom" or "ParentLayer" or "Parent" or "Room" or "Objects" or "Tiles" or "Sequences" or "ParticleSystems")continue;
    try {row[prop.Name]=Describe(prop.GetValue(value),depth+1);}catch{}
   }
   return row;
  }
  var rooms=(IEnumerable)data.GetType().GetProperty("Rooms")!.GetValue(data)!;
  foreach(var room in rooms)if(Named(room)?.ToString()==name[5..]) {
   File.WriteAllText(Path.Combine(args[1],name[5..]+".json"),System.Text.Json.JsonSerializer.Serialize(Describe(room),new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Read "+name);break;
  }
  continue;
 }
 object? found=null;
 foreach(var code in codes) {var n=code.GetType().GetProperty("Name")!.GetValue(code)!;if(n.GetType().GetProperty("Content")!.GetValue(n)!.ToString()==name){found=code;break;}}
 if(found==null){Console.Error.WriteLine("Missing code "+name);Environment.ExitCode=1;continue;}
 var dc=Activator.CreateInstance(ua.GetType("Underanalyzer.Decompiler.DecompileContext")!,new object?[]{global,found,null})!;
 var source=(string)dc.GetType().GetMethod("DecompileToString")!.Invoke(dc,null)!;
 File.WriteAllText(Path.Combine(args[1],name+".gml"),source,System.Text.Encoding.UTF8);Console.WriteLine("Read "+name);
}
} catch(Exception error) {Console.Error.WriteLine(error.GetBaseException().Message);Environment.ExitCode=1;}

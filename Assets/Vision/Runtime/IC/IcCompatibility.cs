using System;
internal static class IcCompatibility
{
 public static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
 public static double Clamp(double n,double lo,double hi)=>Math.Max(lo,Math.Min(hi,n));
 public static float Clamp(float n,float lo,float hi)=>Math.Max(lo,Math.Min(hi,n));
 public static int Clamp(int n,int lo,int hi)=>Math.Max(lo,Math.Min(hi,n));
 public static float Floor(float n)=>(float)Math.Floor(n);
 public static float Min(float a,float b)=>Math.Min(a,b);
}

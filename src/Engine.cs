using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Diagnostics;

static class Engine {
 [DllImport("FairyCore.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int LoadVoice(string dir,double rate);
 [DllImport("FairyCore.dll",CallingConvention=CallingConvention.Cdecl)]static extern int Render(long[] ids,int n,long[] pos,long[] phones,int m,int seed,[Out] short[] data,int cap);
 [DllImport("FairyCore.dll",CallingConvention=CallingConvention.Cdecl)]static extern void UnloadVoice();
 static int Test(){
  int n=0,fail=0;
  foreach(string row in File.ReadLines(@"tests\front.tsv")){
   var pair=row.Split('\t');var chunks=Front.Parse(pair[0]);n++;
   string result=String.Join("|",chunks.Select(c=>String.Join(",",c.phones)));
   if(result!=pair[1]){fail++;Console.Error.WriteLine("different test "+n+" "+result);}
  }
  Console.Error.WriteLine("Matching phonemes "+(n-fail)+"/"+n);
  return fail==0?0:2;
 }
 public static int Main(string[] args){
  Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
  try{
   if(args.Length>0&&args[0]=="--test")return Test();
   double rate=args.Length==0?1:Double.Parse(args[0],CultureInfo.InvariantCulture);
   string text;
   using(var rd=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false,true)))text=rd.ReadToEnd();
   if(text.Length>100000)return 3;
   var parts=Front.Parse(text);if(parts.Count==0)return 0;
   if(LoadVoice(Directory.GetCurrentDirectory(),rate)!=0)return 4;
   try{
    using(var dst=Console.OpenStandardOutput()){
     var pcm=new short[1200*640];
     var raw=new byte[pcm.Length*2];
     int seed=0;
     foreach(var p in parts){
      int n=Render(p.ids.ToArray(),p.ids.Count,p.pos.ToArray(),p.phones.ToArray(),p.phones.Count,seed++,pcm,pcm.Length);
      if(n<1)return 5;
      Buffer.BlockCopy(pcm,0,raw,0,n*2);dst.Write(raw,0,n*2);
      if(p.gap!=0)dst.Write(new byte[64*p.gap],0,64*p.gap);
      dst.Flush();
     }
    }
   }finally{UnloadVoice();}
   return 0;
  }catch(Exception ex){Console.Error.WriteLine("Fairy: "+ex.GetType().Name);return 6;}
 }
}

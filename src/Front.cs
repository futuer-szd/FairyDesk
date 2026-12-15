using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
internal sealed class Piece {
 internal List<long> ids=new List<long>{101}, pos=new List<long>(), phones=new List<long>();
 internal int gap;
}
internal static class Front {
 static Dictionary<string,string> Table(string name){
  var d=new Dictionary<string,string>(StringComparer.Ordinal);
  foreach(var s in File.ReadLines(Path.Combine("data",name+".txt"))){
   int i=s.IndexOf('\t');if(i>0)d[s.Substring(0,i)]=s.Substring(i+1);
  }
  return d;
 }
 static readonly Dictionary<string,string> words=Table("words"),han=Table("han"),symbols=Table("symbols"),roman=Table("roman"),vocab=Table("vocab"),units=Table("units"),terms=Table("terms"),letters=Table("letters"),abbr=Table("abbr");
 static readonly Lazy<Dictionary<string,string>> en=new Lazy<Dictionary<string,string>>(()=>Table("en"));
 static readonly Dictionary<string,string> custom=new Dictionary<string,string>();
 static int maxWord=words.Keys.Max(k=>k.Length);
 const string Digits="零一二三四五六七八九";
 const string Decimal=@"(?:(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.[0-9]+)?|\.[0-9]+)";
 const char English='\ufffc';
 static string Digit(string s){return String.Concat(s.Select(c=>Digits[c-'0']));}
 static string Whole(string n){
  if(n==""||n=="0")return "零";
  if(n.Length>16||n[0]=='0')return Digit(n);
  string[] big={"","万","亿","万亿"},small={"","十","百","千"};
  string r="";bool zero=false;
  for(int i=(n.Length-1)/4;i>=0;i--){
   int k=n.Length-4*i;
   int val=int.Parse(n.Substring(Math.Max(0,k-4),Math.Min(4,k)));
   if(val==0){zero=r!="";continue;}
   if(r!=""&&(zero||val<1000))r+="零";
   zero=false;string sub="";
   for(int j=3;j>=0;j--){
    int digit=val/(int)Math.Pow(10,j)%10;
    if(digit>0){if(zero)sub+="零";sub+=Digits[digit]+small[j];zero=false;}
    else if(sub!="")zero=true;
   }
   r+=sub+big[i];zero=false;
  }
  return r.StartsWith("一十")?r.Substring(1):r;
 }
 static string Number(string s,bool serial=false){
  var a=s.TrimStart('-','+','±').Replace(",","").Split('.');
  return (s[0]=='-'?"负":s[0]=='+'?"正":s[0]=='±'?"正负":"")+(serial?Digit(a[0]):Whole(a[0]))+(a.Length>1?"点"+Digit(a[1]):"");
 }
 static readonly string U="(?:"+String.Join("|",units.Keys.OrderByDescending(x=>x.Length).Select(Regex.Escape))+")";
 static readonly Regex Unit=new Regex(@"\G[ \t]*("+U+@")(?:[ \t]*/[ \t]*("+U+@"))?(?![a-zA-Z0-9μΩ])");
 static readonly Regex lex=new Regex(
  @"(?<pause>\[停顿\s*=?\s*[0-9]{1,5}\s*(?:毫秒|ms)?\])|(?<pin>\[[a-zA-ZüÜ:]+[0-9]\])|(?<han>[\u3400-\u9fff])"+
  @"|(?<date>[1-9][0-9]{3}[-/.年][0-9]{1,2}[-/.月][0-9]{1,2}(?![0-9])(?:日|号)?)"+
  @"|(?<time>(?:[0-1]?[0-9]|2[0-3]):[0-5][0-9](?::[0-5][0-9])?(?![0-9]))"+
  @"|(?<ver>(?:[vV])?[0-9]+(?:\.[0-9]+){2,}|[vV][0-9]+\.[0-9]+)"+
  @"|(?<year>[12][0-9]{3}(?=年))|(?<frac>[0-9]+\s*/\s*[0-9]+(?![0-9.]))"+
  @"|(?<sci>(?:(?<mant>[+-]?"+Decimal+@")\s*(?:[Ee]|[xX×*·]\s*10\s*\^)|10\s*\^)\s*\{?(?<exp>[+-]?[0-9]+)\}?)"+
  @"|(?<num>[+±-]?"+Decimal+@")"+
  @"|(?<eng>(?i:(?:dr|mr|mrs|prof|fig)\.(?=\s*[a-z0-9])|GPT-SoVITS|node\.js|C\+\+|C#|(?:[a-z]\.){2,}|[a-z]+(?:'[a-z]+)?))|>=|<=|!=|==|.",RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
 static readonly Regex Range=new Regex(@"\G[ \t]*[-~–—至到][ \t]*([+-]?"+Decimal+")");
 static readonly Regex Percent=new Regex(@"\G[ \t]*([%‰‱])");
 static readonly Regex Serial=new Regex(@"(?i)(?<![A-Za-z])(?:RTX|GTX|RX|UHD|A|H|i[3579]|ISBN|ID|编号|工号|尾号|电话|手机号|邮编|拨打|验证码|账号)[ \t-]*$");
 static readonly Dictionary<string,string> ops=new Dictionary<string,string>{
 {"×","乘以"},{"*","乘以"},{"÷","除以"},{"±","正负"},{"+","加"},{"=","等于"},{"≈","约等于"},{">","大于"},{"<","小于"},{"≤","小于等于"},{"≥","大于等于"},{"≠","不等于"},{"%","百分号"},{"π","派"},{"α","阿尔法"},{"β","贝塔"},{"γ","伽马"},{"Δ","德尔塔"},{"∞","无穷大"},{"^","的"},{">=","大于等于"},{"<=","小于等于"},{"!=","不等于"},{"==","等于"}};
 static string Spell(string s){return String.Join(" ",s.ToUpperInvariant().Where(c=>c>='A'&&c<='Z').Select(c=>letters[c.ToString()]));}
 static string EnglishPhones(string term){
  string key=term.ToLowerInvariant(),value;
  if(terms.TryGetValue(key,out value))return value;
  if(term=="a")return "AH0";
  if(term.EndsWith("."))term=term.Replace(".","").ToUpperInvariant();
  if(term.Length==1||(term==term.ToUpperInvariant()&&term.Length<=5)||(abbr.ContainsKey(term.ToUpperInvariant())&&!" am us it as is in on ram gan ".Contains(" "+term+" ")))return Spell(term);
  if(en.Value.TryGetValue(key,out value))return value;
  if(key.EndsWith("'s")&&en.Value.TryGetValue(key.Substring(0,key.Length-2),out value))return value+" Z";
  var bits=Regex.Matches(term,"[A-Z]+(?=[A-Z][a-z])|[A-Z]?[a-z]+|[A-Z]+");
  return bits.Count>1?String.Join(" ",bits.Cast<Match>().Select(x=>EnglishPhones(x.Value))):Spell(term);
 }
 static string Measure(string s,Match m,ref int end){
  string v=m.Value;
  if(m.Groups["date"].Success){
   var a=Regex.Matches(v,"[0-9]+");int mo=int.Parse(a[1].Value),day=int.Parse(a[2].Value);
   if(mo<1||mo>12||day<1||day>DateTime.DaysInMonth(int.Parse(a[0].Value),mo))return String.Join("点",a.Cast<Match>().Select(x=>Digit(x.Value)));
   return Digit(a[0].Value)+"年"+Whole(mo.ToString())+"月"+Whole(day.ToString())+"日";
  }
  if(m.Groups["time"].Success){
   var a=v.Split(':');return Whole(int.Parse(a[0]).ToString())+"点"+(a[1]=="00"&&a.Length==2?"整":(a[1]=="00"?"零":Whole(a[1]))+"分")+(a.Length==3?(a[2]=="00"?"零":Whole(a[2]))+"秒":"");
  }
  if(m.Groups["ver"].Success)return (Char.IsLetter(v[0])?"版本":"")+String.Join("点",v.TrimStart('v','V').Split('.').Select(Digit));
  if(m.Groups["year"].Success)return Digit(v);
  if(m.Groups["frac"].Success){var a=v.Split('/');return Whole(a[1].Trim())+"分之"+Whole(a[0].Trim());}
  string r;
  if(m.Groups["sci"].Success)r=(m.Groups["mant"].Success?Number(m.Groups["mant"].Value)+"乘以":"")+"十的"+Number(m.Groups["exp"].Value.TrimStart('+'))+"次方";
  else{
   string prev=s.Substring(Math.Max(0,m.Index-12),Math.Min(12,m.Index));
   bool serial=Serial.IsMatch(prev)||(v.Length==11&&v[0]=='1'&&v.All(Char.IsDigit));
   string op="";
   if(v[0]=='-'&&Regex.IsMatch(prev,@"(?:[%‰°℃]|[0-9]\s*[a-zA-Zμ°]{1,6})\s*$")){op="到";v=v.Substring(1);}
   else if(v[0]=='-'&&Regex.IsMatch(prev,"[a-zA-Z]$")){op=Regex.IsMatch(prev,"(?<![a-zA-Z])[a-z]$")?"减":"";v=v.Substring(1);}
   if(v[0]=='+'&&Regex.IsMatch(prev,@"[0-9)%a-zA-Z]\s*$")){op="加";v=v.Substring(1);}
   r=op+Number(v,serial);
   var range=Range.Match(s,end);
   if(!serial&&range.Success){r+="到"+Number(range.Groups[1].Value);end+=range.Length;}
  }
  var pct=Percent.Match(s,end);
  if(pct.Success){end+=pct.Length;return (r.StartsWith("负")?"负":"")+(pct.Groups[1].Value=="%"?"百分之":pct.Groups[1].Value=="‰"?"千分之":"万分之")+r.TrimStart('负');}
  var u=Unit.Match(s,end);
  if(u.Success){end+=u.Length;if(u.Groups[1].Value=="ppm")return "百万分之"+r;r+=units[u.Groups[1].Value]+(u.Groups[2].Success?"每"+units[u.Groups[2].Value]:"");}
  return r;
 }
 static string Hang(string text,int i,string def){
  string b=text.Substring(Math.Max(0,i-10),Math.Min(i,10)),a=text.Substring(i+1);
  if(Regex.IsMatch(b,"[执运进施实可流飞平并串旅骑步逆通举强自现发履推试放不随出搬前滑言]$"))return "xing2";
  if(b.EndsWith("一")&&Regex.IsMatch(a,"^(人|来到|前往|抵达|访问|走访|参观|到达|赴|去|到|共|乘|离开|来访|[零一二三四五六七八九十百两几多]+[位个]?人)"))return "xing2";
  if(b.EndsWith("人")&&Regex.IsMatch(a,"^(道|横道|天桥)"))return "xing2";
  if(b.EndsWith("同")){
   if(Regex.IsMatch(a,"^(评审|专家|评价|业|交流|竞争|审稿|认可|朋友|合作)"))return "hang2";
   if(Regex.IsMatch(b,"(一起|结伴|一路|相伴|携手|一|[与和][我他她您你]|愿意|陪我|邀你|人|者)同$")||Regex.IsMatch(a,"^(前往|回家|去|到|出发|参加|一路|而来|吗|的旅客|的伙伴)"))return "xing2";
   return "hang2";
  }
  if(Regex.IsMatch(b,"[在能要]$|可以$|继续$")&&Regex.IsMatch(a,"^[走驶动进使医事军]"))return "xing2";
  if(b.EndsWith("单")&&Regex.IsMatch(a,"^[道线街路本]"))return "xing2";
  if(b.EndsWith("五")&&Regex.IsMatch(a,"^(之中|八卦|相生|属|缺|学说)"))return "xing2";
  if(Regex.IsMatch(b,"[这那]$")&&Regex.IsMatch(a,"^(吗|不行|得通|不通)"))return "xing2";
  if(Regex.IsMatch(b,"[银央工农建招支分内外商改入懂排换隔空整跨逐首末本多零一二三四五六七八九十百千万两几每某这那各哪单双按]$|开户$|命令$"))return "hang2";
  if(Regex.IsMatch(b,"[上下]$"))return Regex.IsMatch(a,"^(代码|文字|内容|数据|单元格|注释|标题|第)")?"hang2":"xing2";
  if(Regex.IsMatch(a,"^([业家当号高宽数尾首末距间列名规情会标]|内代码|外代码|索引|编辑器|指针|与列|起始|为空|注释|文本|代码|数据|文字|行出状元|出状元|长(?!度|的|队|路|达))"))return "hang2";
  if(Regex.IsMatch(a,"^[走李政程人驶动进得为使吗文星乐善军踪至骗礼车路刑医囊云啊不事去]"))return "xing2";
  return def;
 }
 static void Phrases(string text,string[] ys,Dictionary<string,string> d,int limit,HashSet<int> locked,Dictionary<int,string> pins){
  for(int i=0;i<text.Length;i++){
   for(int n=Math.Min(limit,text.Length-i);n>0;n--){
    string value;if(!d.TryGetValue(text.Substring(i,n),out value))continue;
    var parts=value.Split(' ');
    for(int q=0;q<n;q++){
     if(q>0)locked.Add(i+q);
     if(pins==null)ys[i+q]=parts[q];else if(!pins.ContainsKey(i+q))pins[i+q]=parts[q];
    }
    i+=n-1;break;
   }
  }
 }
 sealed class Buffer {
  internal StringBuilder text=new StringBuilder();
  internal Dictionary<int,string> pins=new Dictionary<int,string>(),eng=new Dictionary<int,string>();
  internal HashSet<int> atoms=new HashSet<int>();
  internal int Len{get{return text.Length;}}
  internal void Add(string v){if(v.Length<32)for(int j=1;j<v.Length;j++)atoms.Add(Len+j);text.Append(v);}
  internal void Word(string v){eng[Len]=v;text.Append(English);}
  internal void Flush(List<Piece> output,int gap){
   if(Len==0)return;
   if(text[Len-1]==',')text.Length--;
   if(Len==0)return;
   if(".!?".IndexOf(text[Len-1])<0)text.Append('.');
   string s=text.ToString();int len=s.Length;
   var locked=new HashSet<int>();var ys=new string[len];var cost=new double[len+1];
   for(int i=0;i<len;i++){
    string ch=s[i].ToString();
    if(!han.TryGetValue(ch,out ys[i]))ys[i]=ch;
    cost[i+1]=cost[i]+(s[i]==English?Math.Max(1.5,eng[i].Split(' ').Length*.6):1);
   }
   Phrases(s,ys,words,maxWord,locked,null);
   for(int i=0;i<len;i++){
    if(s[i]=='行'){
     ys[i]=Hang(s,i,ys[i]);
     if(i+1<len&&s[i+1]=='长'&&ys[i]=="hang2")ys[i+1]=Regex.IsMatch(s.Substring(i+1),"^长(度|达|的)")?"chang2":"zhang3";
    }
    if(s[i]=='长'&&i>0&&("很更好较最太不稍过偏多漫延超时身全".IndexOf(s[i-1])>=0||s.Substring(0,i).EndsWith("有点"))&&(i+1>=len||"大高出".IndexOf(s[i+1])<0))ys[i]="chang2";
   }
   if(custom.Count>0)Phrases(s,ys,custom,32,locked,pins);
   foreach(var p in pins)ys[p.Key]=p.Value;
   for(int i=0;i<len-1;i++){
    if(pins.ContainsKey(i)||s[i]==English||".,!?".IndexOf(s[i])>=0)continue;
    char next=ys[i+1].Last();
    if((ys[i].EndsWith("3")&&next=='3')||(s[i]=='不'&&next=='4'))ys[i]=ys[i].Substring(0,ys[i].Length-1)+"2";
    if(s[i]=='一'&&ys[i]=="yi1"&&"1234".IndexOf(next)>=0&&(i==0||"第零一二三四五六七八九十".IndexOf(s[i-1])<0))ys[i]=next=='4'?"yi2":"yi4";
   }
   for(int a=0;a<len;){
    int b=len;
    if(cost[len]-cost[a]>34){
     double best=-1e6;
     for(int i=a+1;i<len&&i-a<=34;i++){
      double width=cost[i]-cost[a];if(width>39)break;
      if((width>33&&s[i-1]!=',')||atoms.Contains(i)||",.!?".IndexOf(s[i])>=0)continue;
      int bonus=s[i-1]==','?19:Regex.IsMatch(s.Substring(i),"^(但是|因此|然后|并且|同时|而且|如果|需要|可以|所以|因为|之后|最后|以及|其中|请先|接下来|再将|并将)")?8:
       ("的和或在对向把将每第与了也从于到为是".IndexOf(s[i-1])>=0||"的了着么吗呢吧".IndexOf(s[i])>=0||Regex.IsMatch(s.Substring(Math.Max(0,i-2),Math.Min(i,2)),"^(速度|提高|提升|占用|达到|有了|版本)$"))?-5:0;
      double score=bonus-Math.Abs(width-23)*.75-(locked.Contains(i)?25:0)-Math.Max(0,9-width)*4-Math.Max(0,8-(cost[len]-cost[i]))*3;
      if(score>=best){best=score;b=i;}
     }
     if(b==len){b=a+1;while(b<len&&atoms.Contains(b))b++;}
    }
    int end=s[b-1]==','?b-1:b;
    if(end<=a){a=b;continue;}
    bool english=false,zh=false;
    for(int j=a;j<end;j++){if(s[j]==English)english=true;else if(",.!?".IndexOf(s[j])<0)zh=true;}
    if(!english&&!zh){a=b;continue;}
    Piece part=new Piece();
    bool dot=".!?".IndexOf(s[end-1])<0;
    for(int i=a;i<end+(dot?1:0);i++){
     char ch=i==end?'.':s[i];
     string py=i==end?".":ys[i],ph;
     if(ch==English)ph=eng[i];
     else if(",.!?".IndexOf(ch)>=0)ph=ch.ToString();
     else if(!roman.TryGetValue(py,out ph)){ph="UNK";}
     if(english&&ch=='行'&&py=="hang2")ch='航';
     string token;part.ids.Add(vocab.TryGetValue(ch.ToString(),out token)?int.Parse(token):100);
     foreach(var x in ph.Split(' ')){
      string num;
      if(!symbols.TryGetValue(x,out num))throw new InvalidDataException("Invalid phone");
      part.phones.Add(int.Parse(num));part.pos.Add(ch==English||!zh?0:part.ids.Count-1);
     }
    }
    part.ids.Add(102);part.gap=b==len?gap:end<b?120:70;
    output.Add(part);a=b;
   }
  }
 }
 internal static List<Piece> Parse(string input){
  string file="自定义读音.txt";

  if(File.Exists(file)&&custom.Count==0)foreach(var row in File.ReadLines(file)){
   string val=row.Split('#')[0].Trim();if(val=="")continue;
   var kv=val.Split('=');if(kv.Length!=2)continue;
   string w=kv[0].Trim();var ps=Regex.Split(kv[1].Trim().ToLowerInvariant().Replace("ü","v").Replace("u:","v"),@"\s+");
   if(w.Length==ps.Length&&w.Length<=32&&ps.All(x=>roman.ContainsKey(x)))custom[w]=String.Join(" ",ps);
  }
  string s=Regex.Replace(input.Replace("\r\n","\n").Replace('\r','\n').Replace('−','-').Replace('’','\''),"[⁺⁻⁰¹²³⁴⁵⁶⁷⁸⁹]+",m=>"^"+m.Value.Normalize(NormalizationForm.FormKC).Replace('−','-'));
  s=Regex.Replace(s.Normalize(NormalizationForm.FormKC),@"\.{3,}","…");
  var output=new List<Piece>();Buffer b=new Buffer();
  for(int i=0;i<s.Length;){
   Match m=lex.Match(s,i);int end=m.Index+m.Length;
   if(!m.Success||end<=i)break;
   string v=m.Value,op;
   if(m.Groups["pause"].Success){
    int ms=int.Parse(Regex.Match(v,"[0-9]+").Value);if(ms>5000)throw new InvalidDataException();
    b.Flush(output,ms);b=new Buffer();if(output.Count>0)output.Last().gap=ms;
   }else if(m.Groups["pin"].Success){
    var p=v.Substring(1,v.Length-2).ToLowerInvariant().Replace("ü","v").Replace("u:","v");
    if(b.Len==0||!roman.ContainsKey(p))throw new InvalidDataException();b.pins[b.Len-1]=p;
   }else if(m.Groups["han"].Success)b.Add(v);
   else if(m.Groups["eng"].Success){
    var ph=EnglishPhones(v);
    if(ph.Split(' ').Length<=42)b.Word(ph);
    else for(int k=0;k<v.Length;k+=8){var chunk=Spell(v.Substring(k,Math.Min(8,v.Length-k)));if(chunk!="")b.Word(chunk);}
   }else if(m.Groups["num"].Success||m.Groups["time"].Success||m.Groups["ver"].Success||m.Groups["date"].Success||m.Groups["frac"].Success||m.Groups["sci"].Success||m.Groups["year"].Success)b.Add(Measure(s,m,ref end));
   else if("。.!?;…\n".Contains(v)){
    int gap="!?".Contains(v)?180:v==";"?240:v=="…"?320:v=="\n"?300:120;
    if(b.Len>0){
     if(b.text[b.Len-1]==',')b.text.Length--;
     if("。.!?".Contains(v))b.text.Append(v=="。" ? "." : v);
     b.Flush(output,gap);b=new Buffer();
    }else if(v=="…"&&output.Count>0)output.Last().gap=320;
   }else if(ops.TryGetValue(v,out op))b.Add(op);
   else if(v=="/")b.Add("或");
   else if(v=="~"||v=="–")b.Add("到");
   else if(",、:()—".Contains(v)&&b.Len>0&&b.text[b.Len-1]!=',')b.Add(",");
   i=end;
  }
  b.Flush(output,120);return output;
 }
}

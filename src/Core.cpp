#define NOMINMAX
#define ORT_API_MANUAL_INIT
#include <windows.h>
#include "onnxruntime_cxx_api.h"
#include <vector>
#include <string>
#include <filesystem>
#include <fstream>
#include <array>
#include <numeric>
#include <algorithm>
#include <cmath>
#include <memory>
using namespace std;
namespace fs=std::filesystem;
using V=Ort::Value;
using List=vector<V>;
using I=int64_t;
using F=vector<float>;
using Ids=vector<I>;
static void require(bool ok){if(!ok)throw runtime_error("invalid data");}
struct Net {
 Ort::Session session{nullptr};
 vector<string> in,out;
 vector<const char*> ptrIn,ptrOut;
 void load(Ort::Env& env,fs::path file,bool spin){
  Ort::SessionOptions opts;
  opts.SetIntraOpNumThreads(4).SetInterOpNumThreads(1);
  opts.AddConfigEntry("session.intra_op.allow_spinning",spin?"1":"0");
  session=Ort::Session(env,file.c_str(),opts);
  Ort::AllocatorWithDefaultOptions alloc;
  for(size_t i=0;i<session.GetInputCount();i++)in.emplace_back(session.GetInputNameAllocated(i,alloc).get());
  for(size_t i=0;i<session.GetOutputCount();i++)out.emplace_back(session.GetOutputNameAllocated(i,alloc).get());
  for(auto& k:in)ptrIn.push_back(k.c_str());
  for(auto& k:out)ptrOut.push_back(k.c_str());
 }
 List run(const List& x){
  require(x.size()==in.size());
  return session.Run(Ort::RunOptions{nullptr},ptrIn.data(),x.data(),x.size(),ptrOut.data(),out.size());
 }
};
static F rel(I n){
 F r(n*n*9,0);
 for(I a=0;a<n;++a)
  for(I b=max<I>(0,a-4);b<min<I>(n,a+5);++b)r[(a*n+b)*9+4+b-a]=1;
 return r;
}
struct Voice{
 Ort::Env env{ORT_LOGGING_LEVEL_ERROR,"Fairy"};
 Ort::MemoryInfo mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
 Net bert,gpt,ac,decoder;
 F prefix,ge,txt,audio,proj,bias,cb,tp,ap,draws,noise;
 vector<int> tokens;
 float empty=0;
 double speed;
 template<class T> V tensor(vector<T>& v,initializer_list<I> dims){
  return V::CreateTensor<T>(mem,v.data(),v.size(),dims.begin(),dims.size());
 }
 template<class T> void read(ifstream& f,vector<T>& v,size_t n){
  v.resize(n);f.read((char*)v.data(),n*sizeof(T));require(f.good());
 }
 Voice(fs::path root,double rate):speed(rate){
  require(rate>=.70&&rate<=1.50);
  ifstream f(root/L"data"/L"fairy.dat",ios::binary);
  vector<int> info;read(f,info,3);
  require(info[0]==20261215&&info[1]==53&&info[2]==155);
  read(f,prefix,info[1]*512);read(f,tokens,info[2]);read(f,ge,512);
  read(f,txt,732*512);read(f,audio,1025*512);read(f,proj,1024*512);read(f,bias,512);
  read(f,cb,1024*768);read(f,tp,1600*512);read(f,ap,1600*512);
  read(f,draws,256*420);read(f,noise,8*192*1200);
  auto dir=root/L"models";
  bert.load(env,dir/L"bert8.onnx",false);
  ac.load(env,dir/(rate==1?L"acoustic.onnx":L"acoustic-rate.onnx"),false);
  decoder.load(env,dir/L"decoder.onnx",false);
  gpt.load(env,dir/L"gpt8.onnx",true);
 }
 F embed(Ids& ids,Ids& positions,Ids& phones){
  Ids indices(ids.size());iota(indices.begin(),indices.end(),0);
  I len=ids.size();List x;
  x.push_back(tensor(ids,{1,len}));x.push_back(tensor(indices,{1,len}));
  auto y=bert.run(x);
  auto features=y[0].GetTensorData<float>();
  require(y[0].GetTensorTypeAndShapeInfo().GetElementCount()==1024*len);
  F z=prefix;
  for(size_t i=0;i<phones.size();++i){
   I p=phones[i],row=positions[i];
   require(p>=0&&p<732&&row>=0&&row<len);
   for(int j=0;j<512;j++){
    float value=0;
    if(row){
     auto w=&proj[j*1024];auto src=features+row*1024;
     for(int k=0;k<1024;k++)value+=src[k]*w[k];
    }
    z.push_back((txt[p*512+j]+value)+bias[j]);
   }
  }
  return z;
 }
 vector<int> generate(F& z,int seed){
  int t=int(z.size()/512),n=int(tokens.size()),s=t+n;
  require(s<1500);
  for(int i=0;i<t*512;i++)z[i]+=tp[i];
  auto push=[&](int token,int pos){
   require(token>=0&&token<1024&&pos<1600);
   for(int i=0;i<512;i++)z.push_back(audio[token*512+i]+ap[pos*512+i]);
  };
  bool seen[1025]={};
  for(int j=0;j<n;j++){push(tokens[j],j);seen[tokens[j]]=true;}
  F mask(s*s);
  for(int r=0;r<s;r++)fill(mask.begin()+r*s+max(t,r+1),mask.begin()+(r+1)*s,-10000.f);
  vector<int> codes;List prev;
  for(int step=0;step<420;step++){
   I L=step?1:s;
   List x;x.reserve(50);x.push_back(tensor(z,{1,L,512}));x.push_back(tensor(mask,{1,1,L,s+step}));
   if(step==0){
    const I dims[]={1,16,0,32};
    for(int j=0;j<48;j++)x.push_back(V::CreateTensor<float>(mem,&empty,0,dims,4));
   }else{
    require(prev.size()==49);
    for(int j=1;j<=48;j++)x.push_back(move(prev[j]));
   }
   prev=gpt.run(x);
   require(prev[0].GetTensorTypeAndShapeInfo().GetElementCount()==1025);
   auto v=prev[0].GetTensorMutableData<float>();
   for(int j=0;j<1025;j++)if(seen[j])v[j]=v[j]<0?v[j]*1.35f:v[j]/1.35f;
   if(step<11)v[1024]=-1e5f;
   array<int,1025> order;
   iota(order.begin(),order.end(),0);
   partial_sort(order.begin(),order.begin()+10,order.end(),[&](int a,int b){return v[a]>v[b];});
   if(order[0]==1024)break;
   float vals[10];double total=0;
   for(int j=0;j<10;j++){vals[j]=expf((v[order[j]]-v[order[0]])/.8f);total+=vals[j];}
   double r=draws[(seed%256)*420+step]*total;int j=0;
   while(j<9&&r>=vals[j])r-=vals[j++];
   int c=order[j];if(c==1024)break;
   seen[c]=true;codes.push_back(c);
   z.clear();push(c,n+step);
   mask.assign(s+step+1,0.f);
  }
  require(codes.size()>=11&&codes.size()<420);
  return codes;
 }
 vector<short> synth(Ids& ids,Ids& pos,Ids& phones,int seed){
  auto z=embed(ids,pos,phones);
  auto codes=generate(z,seed);
  I src=codes.size()*2,frames=I(nearbyint(src/speed)),count=phones.size();
  require(frames>0&&frames<=1200);
  F quant(src*768);
  for(int j=0;j<768;++j)for(int k=0;k<src;++k)quant[j*src+k]=cb[codes[k/2]*768+j];
  F r=rel(src),rt=rel(count);
  List x;
  x.push_back(tensor(quant,{1,768,src}));x.push_back(tensor(phones,{1,count}));
  x.push_back(tensor(ge,{1,512,1}));
  I shape[]={1,192,frames};
  x.push_back(V::CreateTensor<float>(mem,noise.data()+(seed%8)*192*1200,192*frames,shape,3));
  x.push_back(tensor(r,{src,src,9}));x.push_back(tensor(rt,{count,count,9}));
  Ids lo(frames),hi(frames);F frac(frames);
  if(speed!=1){
   for(int j=0;j<frames;++j){
    float a=clamp((j+.5f)*(float(src)/frames)-.5f,0.f,float(src-1));
    lo[j]=I(a);hi[j]=min(src-1,lo[j]+1);frac[j]=a-lo[j];
   }
   x.push_back(tensor(lo,{frames}));x.push_back(tensor(hi,{frames}));x.push_back(tensor(frac,{1,1,frames}));
  }
  auto h=ac.run(x);h.push_back(tensor(ge,{1,512,1}));
  auto y=decoder.run(h);
  auto pcm=y[0].GetTensorData<float>();
  auto size=y[0].GetTensorTypeAndShapeInfo().GetElementCount();
  require(size==frames*640);
  vector<short> wave(size);float peak=0;
  for(size_t i=0;i<size;i++){
   require(isfinite(pcm[i]));peak=max(peak,abs(pcm[i]));
   wave[i]=short(clamp(pcm[i],-1.f,1.f)*32000.f);
  }
  require(peak>.0001f);
  return wave;
 }
};
static unique_ptr<Voice> engine;
extern "C" __declspec(dllexport) int __cdecl LoadVoice(const wchar_t* path,double speed){
 try{
  auto dll=fs::path(path)/L"onnxruntime.dll";
  auto mod=LoadLibraryExW(dll.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
  require(mod!=nullptr);
  auto get=(decltype(&OrtGetApiBase))GetProcAddress(mod,"OrtGetApiBase");require(get!=nullptr);
  auto api=get()->GetApi(ORT_API_VERSION);require(api!=nullptr);Ort::InitApi(api);
  engine=make_unique<Voice>(fs::path(path),speed);return 0;
 }catch(const exception& e){fprintf(stderr,"Fairy load: %.180s\n",e.what());return -1;}
}
extern "C" __declspec(dllexport) int __cdecl Render(const I* id,int n,const I* pos,const I* ph,int m,int seed,short* out,int cap){
 try{
  require(engine&&n>2&&n<=512&&m>=1&&m<=512&&seed>=0);
  Ids ids(id,id+n),idx(pos,pos+m),phones(ph,ph+m);
  auto result=engine->synth(ids,idx,phones,seed);
  require(result.size()<=size_t(cap));copy(result.begin(),result.end(),out);
  return int(result.size());
 }catch(const exception& e){fprintf(stderr,"Fairy render: %.180s\n",e.what());return -1;}
}
extern "C" __declspec(dllexport) void __cdecl UnloadVoice(){engine.reset();}

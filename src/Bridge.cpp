#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <sapi.h>
#include <sapiddk.h>

#include <atomic>
#include <algorithm>
#include <thread>
#include <string>
#include <vector>
#include <deque>
#include <mutex>
#include <condition_variable>
#include <cmath>
#include <filesystem>
#include <memory>
#include <chrono>
#include <stdexcept>
#include <wrl/client.h>
using namespace std;
using namespace std::chrono_literals;
using Microsoft::WRL::ComPtr;
namespace fs=std::filesystem;
const CLSID FairyId={0xdd717d1a,0x9445,0x4907,{0x89,0x13,0xf6,0xbf,0x4a,0x91,0x24,0x19}};
static HMODULE module;
static atomic<long> locks{};
BOOL WINAPI DllMain(HINSTANCE m,DWORD why,void*){if(why==DLL_PROCESS_ATTACH) module=m;return TRUE;}
static void check(bool b){ if(!b)throw runtime_error("Fairy SAPI"); }
struct Handle {
 HANDLE h;
 Handle(HANDLE v=nullptr):h(v){}
 Handle(const Handle&)=delete;
 ~Handle(){if(h)CloseHandle(h);}
};
static fs::path root(){
 wchar_t path[32768];
 auto n=GetModuleFileNameW(module,path,32768);
 check(n && n<32768);
 return fs::path(path).parent_path().parent_path();
}
struct Queue {
 mutex m;
 condition_variable cv;
 deque<vector<short>> pcm;
 bool done=false,quit=false;
 HRESULT result=S_OK;
 void push(vector<short> data){
  unique_lock lock(m);
  cv.wait(lock,[&]{return quit||pcm.size()<80;});
  check(!quit);
  pcm.push_back(move(data));
  cv.notify_all();
 }
};
struct Child {
 Handle job{CreateJobObjectW(nullptr,nullptr)},proc,writer,reader;
 void launch(long rate){
  JOBOBJECT_EXTENDED_LIMIT_INFORMATION ji{};
  ji.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
  check(SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&ji,sizeof ji));
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  Handle input,output,err{CreateFileW(L"NUL",GENERIC_WRITE,FILE_SHARE_WRITE|FILE_SHARE_READ,&sa,OPEN_EXISTING,0,nullptr)};
  check(err.h!=INVALID_HANDLE_VALUE);
  check(CreatePipe(&input.h,&writer.h,&sa,65536));
  check(CreatePipe(&reader.h,&output.h,&sa,65536));
  check(SetHandleInformation(writer.h,HANDLE_FLAG_INHERIT,0));
  check(SetHandleInformation(reader.h,HANDLE_FLAG_INHERIT,0));
  HANDLE handles[]={input.h,output.h,err.h};
  SIZE_T len=0;InitializeProcThreadAttributeList(nullptr,1,0,&len);
  vector<BYTE> store(len);
  STARTUPINFOEXW si{};si.StartupInfo.cb=sizeof(si);
  si.StartupInfo.dwFlags=STARTF_USESTDHANDLES;si.StartupInfo.hStdInput=input.h;
  si.StartupInfo.hStdOutput=output.h;si.StartupInfo.hStdError=err.h;
  si.lpAttributeList=(LPPROC_THREAD_ATTRIBUTE_LIST)store.data();
  check(InitializeProcThreadAttributeList(si.lpAttributeList,1,0,&len));
  struct Cleanup{LPPROC_THREAD_ATTRIBUTE_LIST a;~Cleanup(){DeleteProcThreadAttributeList(a);}} cleanup{si.lpAttributeList};
  check(UpdateProcThreadAttribute(si.lpAttributeList,0,PROC_THREAD_ATTRIBUTE_HANDLE_LIST,handles,sizeof handles,nullptr,nullptr));
  auto dir=root(),exe=dir/L"FairyEngine.exe";
  int pct=clamp((int)round(100*pow(1.055,clamp(rate,-10L,10L))),70,150);
  auto cmd=L"\""+exe.wstring()+L"\" "+to_wstring(pct/100)+L"."+(pct%100<10?L"0":L"")+to_wstring(pct%100);
  PROCESS_INFORMATION pi{};
  check(CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,TRUE,CREATE_NO_WINDOW|CREATE_SUSPENDED|EXTENDED_STARTUPINFO_PRESENT,nullptr,dir.c_str(),&si.StartupInfo,&pi));
  proc.h=pi.hProcess;Handle threadHandle(pi.hThread);
  check(AssignProcessToJobObject(job.h,proc.h));check(ResumeThread(threadHandle.h)!=DWORD(-1));
 }
 void transmit(Queue& q,const wstring& text){
  int n=WideCharToMultiByte(CP_UTF8,0,text.data(),int(text.size()),nullptr,0,nullptr,nullptr);check(n>0);
  string raw(n,0);check(WideCharToMultiByte(CP_UTF8,0,text.data(),int(text.size()),raw.data(),n,nullptr,nullptr)==n);
  DWORD done=0,size=0;
  while(done<raw.size()){
   check(WriteFile(writer.h,raw.data()+done,n-done,&size,nullptr)&&size);done+=size;
  }
  CloseHandle(writer.h);writer.h=nullptr;
  BYTE data[8192];DWORD extra=0;
  for(;;){
   if(!ReadFile(reader.h,data+extra,sizeof(data)-extra,&size,nullptr)){check(GetLastError()==ERROR_BROKEN_PIPE);break;}
   if(!size)break;
   size+=extra;
   if(size>=2){vector<short> block(size/2);memcpy(block.data(),data,block.size()*2);q.push(move(block));}
   extra=size%2;if(extra)data[0]=data[size-1];
  }
  DWORD rc=1;
  check(!extra&&WaitForSingleObject(proc.h,5000)==WAIT_OBJECT_0&&GetExitCodeProcess(proc.h,&rc)&&rc==0);
 }
 void stop(){
  if(proc.h&&WaitForSingleObject(proc.h,0)==WAIT_TIMEOUT){TerminateProcess(proc.h,0);WaitForSingleObject(proc.h,2000);}
 }
 ~Child(){stop();}
};
static bool aborted(ISpTTSEngineSite* site){
 DWORD flags=site->GetActions();
 if(flags&SPVES_SKIP)site->CompleteSkip(0);
 return !!(flags&SPVES_ABORT);
}
static HRESULT pump(Queue& q,ISpTTSEngineSite* site,vector<short>* save){
 USHORT vol=100;site->GetVolume(&vol);
 for(;;){
  if(aborted(site))return S_FALSE;
  unique_lock lock(q.m);
  if(q.pcm.empty()){
   if(q.done)return q.result;
   q.cv.wait_for(lock,40ms);continue;
  }
  auto samples=move(q.pcm.front());q.pcm.pop_front();lock.unlock();q.cv.notify_all();
  if(save&&save->size()<=8000000)save->insert(save->end(),samples.begin(),samples.end());
  if(site->GetActions()&SPVES_VOLUME)site->GetVolume(&vol);
  if(vol<100)for(auto& v:samples)v=short(int(v)*vol/100);
  ULONG at=0,len=ULONG(samples.size()*2);
  while(at<len){
   if(aborted(site))return S_FALSE;
   // System.Speech accepts all bytes but leaves pcbWritten untouched.
   ULONG count=len-at;
   HRESULT hr=site->Write((BYTE*)samples.data()+at,len-at,&count);
   if(FAILED(hr))return hr;
   if(!count||count>len-at)return E_FAIL;
   at+=count;
  }
 }
}
struct LastAudio {
 wstring text;
 long rate=0;
 vector<short> samples;
};
static LastAudio last;
static bool option(const wchar_t* name){
 wchar_t buf[4]={};
 return GetEnvironmentVariableW(name,buf,4)==1 && buf[0]=='1';
}
static HRESULT render(ISpTTSEngineSite* site,const wstring& text){
 if(text.find_first_not_of(L" \r\n\t")==wstring::npos)return S_OK;
 Handle gate(CreateMutexW(nullptr,FALSE,L"Local\\FairySapi_dd717d1a_model"));
 check(gate.h!=nullptr);
 for(;;){
  if(aborted(site))return S_OK;
  DWORD state=WaitForSingleObject(gate.h,50);
  if(state==WAIT_OBJECT_0||state==WAIT_ABANDONED)break;
  check(state==WAIT_TIMEOUT);
 }
 struct Unlock{HANDLE h;~Unlock(){ReleaseMutex(h);}} unlock{gate.h};
 long rate=0;site->GetRate(&rate);
 bool cache=option(L"FAIRY_REPLAY_IN_MEMORY");
 if(cache&&last.text==text&&last.rate==rate&&!last.samples.empty()){
  Queue hit;
  for(size_t pos=0;pos<last.samples.size();pos+=4096){
   auto end=min(last.samples.size(),pos+4096);
   hit.pcm.emplace_back(last.samples.begin()+pos,last.samples.begin()+end);
  }
  hit.done=true;
  HRESULT hr=pump(hit,site,nullptr);
  return hr==S_FALSE?S_OK:hr;
 }
 last=LastAudio{};
 Child child;Queue q;
 check(text.size()<=100000);
 child.launch(rate);
 thread io([&](){
  HRESULT status=S_OK;
  try{child.transmit(q,text);}catch(...){status=E_FAIL;}
  lock_guard lock(q.m);q.result=status;q.done=true;q.cv.notify_all();
 });
 HRESULT hr=E_FAIL;
 try{hr=pump(q,site,cache?&last.samples:nullptr);}catch(...){}
 {lock_guard lock(q.m);q.quit=true;q.cv.notify_all();}
 child.stop();io.join();
 if(hr==S_OK&&cache&&last.samples.size()<=8000000){last.text=text;last.rate=rate;}else last=LastAudio{};
 return hr==S_FALSE?S_OK:hr;
}
struct Engine final : ISpTTSEngine,ISpObjectWithToken {
 atomic<ULONG> refs{1};ComPtr<ISpObjectToken> token;
 Engine(){++locks;} ~Engine(){--locks;}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override{
  if(!out)return E_POINTER;
  *out=nullptr;
  if(id==IID_IUnknown||id==__uuidof(ISpTTSEngine))*out=static_cast<ISpTTSEngine*>(this);
  else if(id==__uuidof(ISpObjectWithToken))*out=static_cast<ISpObjectWithToken*>(this);
  else return E_NOINTERFACE;
  AddRef();return S_OK;
 }
 ULONG STDMETHODCALLTYPE AddRef()override{return ++refs;}
 ULONG STDMETHODCALLTYPE Release()override{auto n=--refs;if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE SetObjectToken(ISpObjectToken*t) override{token=t;return S_OK;}
 HRESULT STDMETHODCALLTYPE GetObjectToken(ISpObjectToken**out) override{return out?token.CopyTo(out):E_POINTER;}
 HRESULT STDMETHODCALLTYPE GetOutputFormat(const GUID*,const WAVEFORMATEX*,GUID* id,WAVEFORMATEX** out) override{
  if(!id||!out)return E_POINTER;
  *id=SPDFID_WaveFormatEx;
  *out=(WAVEFORMATEX*)CoTaskMemAlloc(sizeof(WAVEFORMATEX));
  if(!*out)return E_OUTOFMEMORY;
  **out={WAVE_FORMAT_PCM,1,32000,64000,2,16,0};
  return S_OK;
 }
 HRESULT STDMETHODCALLTYPE Speak(DWORD,REFGUID,const WAVEFORMATEX* fmt,const SPVTEXTFRAG* frag,ISpTTSEngineSite* site) override{
  if(!site||!fmt)return E_POINTER;
  if(fmt->nSamplesPerSec!=32000||fmt->nChannels!=1||fmt->wBitsPerSample!=16)return E_INVALIDARG;
  try{
   wstring text;
   for(auto f=frag;f;f=f->pNext){
    switch(f->State.eAction){
    case SPVA_Speak:case SPVA_Pronounce:case SPVA_SpellOut:
     if(f->pTextStart)text.append(f->pTextStart,f->ulTextLen);break;
    case SPVA_Silence:case SPVA_Section:
     if(!text.empty())text+=L"。";break;
    }
   }
   return render(site,text);
  }catch(...){return E_FAIL;}
 }
};
struct Factory final : IClassFactory {
 atomic<ULONG> refs{1};
 Factory(){++locks;}~Factory(){--locks;}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void**out) override{
  if(!out)return E_POINTER;*out=nullptr;
  if(id!=IID_IUnknown&&id!=IID_IClassFactory)return E_NOINTERFACE;
  *out=static_cast<IClassFactory*>(this);AddRef();return S_OK;
 }
 ULONG STDMETHODCALLTYPE AddRef()override{return ++refs;}
 ULONG STDMETHODCALLTYPE Release()override{auto n=--refs;if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID id,void**out)override{
  if(outer)return CLASS_E_NOAGGREGATION;
  auto e=new(nothrow) Engine;if(!e)return E_OUTOFMEMORY;
  HRESULT hr=e->QueryInterface(id,out);e->Release();return hr;
 }
 HRESULT STDMETHODCALLTYPE LockServer(BOOL lock)override{locks+=lock?1:-1;return S_OK;}
};
extern "C" HRESULT WINAPI DllCanUnloadNow(){return locks==0?S_OK:S_FALSE;}
extern "C" HRESULT WINAPI DllGetClassObject(REFCLSID cls,REFIID id,void**out){
 if(cls!=FairyId)return CLASS_E_CLASSNOTAVAILABLE;
 auto f=new(nothrow) Factory;if(!f)return E_OUTOFMEMORY;
 HRESULT hr=f->QueryInterface(id,out);f->Release();return hr;
}




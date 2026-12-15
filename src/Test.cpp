#define NOMINMAX
#include <windows.h>
#include <sapi.h>
#include <sapiddk.h>
#include <wrl/client.h>
#include <string>
#include <vector>
#include <algorithm>
#include <cstdio>
#include <filesystem>
using namespace std;
using Microsoft::WRL::ComPtr;
static void verify(HRESULT hr){ if(FAILED(hr)){printf("FAILED 0x%08lx\n",hr);throw hr;} }
struct Sink final:ISpTTSEngineSite{
 ULONGLONG begin=GetTickCount64(),first=0;
 DWORD abortAt=0;
 vector<BYTE> bytes;
 ULONG STDMETHODCALLTYPE AddRef()override{return 2;}
 ULONG STDMETHODCALLTYPE Release()override{return 1;}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void**out)override{
  if(id!=IID_IUnknown&&id!=__uuidof(ISpTTSEngineSite)&&id!=__uuidof(ISpEventSink))return E_NOINTERFACE;
  *out=this;return S_OK;
 }
 HRESULT STDMETHODCALLTYPE AddEvents(const SPEVENT*,ULONG)override{return S_OK;}
 HRESULT STDMETHODCALLTYPE GetEventInterest(ULONGLONG* p)override{*p=0;return S_OK;}
 DWORD STDMETHODCALLTYPE GetActions()override{return (abortAt&&GetTickCount64()-begin>=abortAt)?SPVES_ABORT:0;}
 HRESULT STDMETHODCALLTYPE Write(const void* data,ULONG count,ULONG* n)override{
  if(!first){first=GetTickCount64()-begin;printf("First PCM %llu ms\n",first);fflush(stdout);}
  *n=min(ULONG(2000),count);
  bytes.insert(bytes.end(),(BYTE*)data,(BYTE*)data+*n);return S_OK;
 }
 HRESULT STDMETHODCALLTYPE GetRate(long*r)override{*r=0;return S_OK;}
 HRESULT STDMETHODCALLTYPE GetVolume(USHORT*v)override{*v=100;return S_OK;}
 HRESULT STDMETHODCALLTYPE GetSkipInfo(SPVSKIPTYPE*,long*)override{return E_NOTIMPL;}
 HRESULT STDMETHODCALLTYPE CompleteSkip(long)override{return S_OK;}
};
int wmain(int argc,wchar_t**argv){
 if(argc<2)return 2;
 CoInitializeEx(nullptr,COINIT_MULTITHREADED);
 try{
  wchar_t path[MAX_PATH];GetModuleFileNameW(nullptr,path,MAX_PATH);
  auto m=LoadLibraryW((filesystem::path(path).parent_path()/L"FairySapi.dll").c_str());
  if(!m)return 3;
  auto factory=(HRESULT(WINAPI*)(REFCLSID,REFIID,void**))GetProcAddress(m,"DllGetClassObject");
  if(!factory)return 4;
  CLSID cls{};verify(CLSIDFromString(L"{DD717D1A-9445-4907-8913-F6BF4A912419}",&cls));
  ComPtr<IClassFactory> f;verify(factory(cls,IID_PPV_ARGS(&f)));
  ComPtr<ISpTTSEngine> engine;verify(f->CreateInstance(nullptr,IID_PPV_ARGS(&engine)));
  GUID fmt{};WAVEFORMATEX* wave=nullptr;
  verify(engine->GetOutputFormat(nullptr,nullptr,&fmt,&wave));
  if(wave->nSamplesPerSec!=32000||wave->nChannels!=1||wave->wBitsPerSample!=16)return 5;
  SPVTEXTFRAG frag{};
  frag.pTextStart=L"主人，测试完成了。您可以继续工作，也可以先休息一会儿。剩下的事情就交给我吧。";
  if(argc>2)frag.pTextStart=L"主人，测试完成了。您可以继续工作，也可以先休息一会儿。剩下的事情就交给我吧。今天的实验数据已经整理完毕。请先查看第一组结果，再核对第二组记录。如果需要调整参数，我会重新计算。";
  frag.ulTextLen=ULONG(wcslen(frag.pTextStart));
  Sink sink;
  bool cancel=wstring(argv[1])==L"cancel";
  if(cancel)sink.abortAt=600;
  verify(engine->Speak(0,fmt,wave,&frag,&sink));
  auto ms=GetTickCount64()-sink.begin;
  printf("Done %llu ms, %zu PCM bytes\n",ms,sink.bytes.size());
  CoTaskMemFree(wave);
  if(cancel)return (ms>=550&&ms<2000&&sink.bytes.empty())?0:6;
  if(!sink.first||sink.bytes.size()<64000||ms<sink.first+500)return 7;
  FILE* target=nullptr;
  if(_wfopen_s(&target,argv[1],L"wbx"))return 8;
  fwrite(sink.bytes.data(),1,sink.bytes.size(),target);fclose(target);
 }catch(...){return 1;}
 CoUninitialize();return 0;
}



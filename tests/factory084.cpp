#include <windows.h>
#include <cstring>
struct Info { unsigned char id[16]; int count; char category[32],name[64]; };
static_assert(sizeof(Info)==116);
struct Factory {
 virtual int query(const void*,void**){return -1;}
 virtual unsigned addRef(){return 1;}
 virtual unsigned release(){return 0;}
 virtual int vendor(void*){return -1;}
 virtual int count(){return 1;}
 virtual int info(int,Info* row){
  *row=Info{{1},1,"Audio Module Class","VM Test Factory"};
  return 0;
 }
 virtual int create(const void*,const void*,void**){return -1;}
};
static Factory factory;
extern "C" __declspec(dllexport) Factory* GetPluginFactory(){
 wchar_t mode[16]={};
 GetEnvironmentVariableW(L"VM_FIXTURE",mode,16);
 if(!wcscmp(mode,L"crash"))TerminateProcess(GetCurrentProcess(),77);
 if(!wcscmp(mode,L"hang"))Sleep(INFINITE);
 return &factory;
}

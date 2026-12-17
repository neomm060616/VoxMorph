#include <cassert>
#include <cmath>
#include <iostream>
struct Pair {float l,r;};
#include "../src/meter086.hpp"
int main(){
 MeterPair m;Pair tone[480];double v[4];
 for(int side:{0,1}){
  for(int i=0;i<480;i++){
   float x=.5f*std::sin(2*3.141592653589793*i/48);
   tone[i]=side?Pair{0,x}:Pair{x,0};
  }
  m.write(tone,480);m.readStereo(v);
  assert(std::abs(v[2*side]-.35355339)<1e-5&&v[2*side+1]==.5);
  assert(v[2-2*side]==0&&v[3-2*side]==0&&std::abs(m.rms-.25)<1e-5);
  std::cout<<(side?"R":"L")<<" RMS "<<v[2*side]<<" peak "<<v[2*side+1]<<" opposite silent\n";
 }
 Pair clip={1,-.125f};m.write(&clip,1);m.write(tone,480);m.readStereo(v);
 assert(v[1]==1&&v[3]==.5);m.readStereo(v);assert(!v[1]&&!v[3]);
 m.reset();m.readStereo(v);for(auto x:v)assert(!x);
}

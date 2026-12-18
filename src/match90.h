#pragma once
struct Match90;
Match90* create90(const float*);
void destroy90(Match90*);
bool process90(Match90*,const float*,float*,int);
bool safe90(Match90*);
int latency90(Match90*);
extern Match90* match90;

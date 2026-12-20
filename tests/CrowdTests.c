/* Test the same control path as the game DLL, with simulated engine objects. */
#include "../src/Crowds.c"
#undef NDEBUG
#include <assert.h>
static int humans = 4, master = 33, id, owns = 1;
static unsigned char level[0xa40], manager[0x600], *world;
static const char *map = "slums";
static void *levelOf(void *p) { (void)p; return level; }
static const char *nameOf(void *p) { (void)p; return map; }
static int getId(void *p) { (void)p; return id; }
static unsigned short local(void *p) { (void)p; return 3; }
static unsigned net(void *p,unsigned short k) { (void)p; return 30+k; }
static unsigned leader(void *p) { (void)p; return (unsigned)master; }
static unsigned char exists(void *p,unsigned k) { (void)p; return k!=0xffffffffu; }
static unsigned char owner(void *p) { (void)p; return (unsigned char)owns; }
static int count(void *p,int kind) { (void)p; assert(kind==0); return humans; }
static unsigned char objs[MAX_ZONES][0x100];
static int sweep(char key,int seats,int settle) {
    int n=0;
    humans=seats;
    nextSample=0;
    if(settle) roster.since=GetTickCount64()-3100;
    for(int k=0;k<nZones;k++) {
        if(zones[k].map!=key) continue;
        id=zones[k].id;
        visit(objs[k]);
        n += objs[k][EXCLUDED];
    }
    return n;
}
int main(int argc,char **argv) {
    assert(argc==2);
    SetEnvironmentVariableA("H6_ZONES",argv[1]);
    assert(readZones() && nZones==381);
    game = world = calloc(GAME+0x100,1);
    assert(world);
    *(void **)(game+GAME)=world;
    *(void **)(game+IGAME)=world;
    *(void **)(level+0x9e0)=manager;
    countHumans=count; getLevel=levelOf; levelName=nameOf; objectId=getId;
    localId=local; netId=net; masterId=leader; validId=exists; authority=owner; step=20;
    for(int i=0;i<2;i++){
        char key=i?'T':'S';
        map=i?"old_town":"slums";
        int base=i?10:12;
        *(int *)(manager+0x568)=base;
        int total=i?217:164;
        assert(!sweep(key,1,0) && !sweep(key,4,0));
        assert(!sweep(key,5,0));
        int five=sweep(key,5,1);
        assert(five>0 && five<total && sweep(key,5,1)==five);
        assert(sweep(key,6,0)==five);
        int six=sweep(key,6,1);
        assert(six>five && six<=total && sweep(key,6,1)==six);
        printf("%s at four/five/six simulated survivors: 0/%d/%d out of %d zones use full density.\n",map,five,six,total);
        assert(sweep(key,5,0)==five && sweep(key,4,0)==0);
        assert(sweep(key,6,0)==0 && sweep(key,6,1)==six);
        master=34;
        assert(sweep(key,6,0)==0);
        master=33;owns=0;
        assert(!sweep(key,6,0) && !sweep(key,6,1));
        owns=1;step=0;
        assert(!sweep(key,6,1));
        step=20;
        *(int *)(manager+0x568)=3;
        assert(!sweep(key,6,1));
        *(int *)(manager+0x568)=base;
        assert(sweep(key,6,1)==six);
        assert(!sweep(key,7,0));
        int x=i?164:0;
        while(!extra_density(zones[x].id,base,6,20)) x++;
        objs[x][EXCLUDED]=1;
        sweep(key,6,0);sweep(key,6,1);sweep(key,4,0);
        assert(objs[x][EXCLUDED]==1);
        objs[x][EXCLUDED]=0;
        objs[x][0xd4]=1;
        sweep(key,6,0);assert(sweep(key,6,1)==six-1);
        objs[x][0xd4]=0;
        assert(sweep(key,1,0)==0);
    }
    map="arena";
    assert(!sweep('T',6,0) && !sweep('T',6,1));
    for(int i=0;i<nZones;i++){
        int m=zones[i].map=='S'?12:10;
        for(int k=0;k<=30;k++){
            int a=extra_density(zones[i].id,m,5,k);
            int b=extra_density(zones[i].id,m,6,k);
            assert(!a || b);
            assert(!extra_density(zones[i].id,m,4,k));
            assert(!extra_density(zones[i].id,m,7,k));
            if(k==0) assert(!a && !b);
            if(k<30 && b) assert(extra_density(zones[i].id,m,6,k+1));
        }
    }
    assert(added==restored);
    printf("Native test passed. %d promotions and %d restorations. No game connection.\n",added,restored);
    free(world);
    return 0;
}

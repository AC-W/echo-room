// Object space in millimetres. The eyes are glassy and slightly unequal.
// Fixed smile, fine radial iris structure and a second row of crowded teeth.
float TenantHash(float2 p)
{
    float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
    q+=dot(q,q.yzx+19.19);
    return frac((q.x+q.y)*q.z);
}

float TenantNoise(float2 p)
{
    float2 k=floor(p),u=frac(p);
    u=u*u*(3-2*u);
    return lerp(lerp(TenantHash(k),TenantHash(k+float2(1,0)),u.x),
        lerp(TenantHash(k+float2(0,1)),TenantHash(k+1),u.x),u.y);
}

float TenantSkin(float3 p,float light,float motion)
{
    p*=1000;
    float2 uv=p.xy;
    float x=abs(p.x), y=p.y;
    float side=step(0,p.x);
    float uneven=TenantNoise(uv*.26)*.44+TenantNoise(uv*.76)*.33+TenantNoise(uv*2.82)*.23;
    float pores=TenantNoise(uv*4.1);
    float flesh=light*(.61+.46*uneven+.12*pores);
    if(p.z < -45 || x>67)return flesh*.44;
    float2 eye=float2(x-31.5,y-8.7+(x-30)*.081+side*1.4);
    float lid=length(eye/float2(16.8,9.3-side*1.25))+.109*pow(abs(eye.x)/17,2)+.067*(uneven-.5);
    float socket=length((eye+float2(1,1))/float2(22,19));
    flesh*=.11+.89*smoothstep(.48,1.37,socket+.19*(uneven-.5));
    float brow=eye.y-17+pow((eye.x+1)/7,2);
    flesh*=1-.74*exp(-abs(brow)*.45)*smoothstep(2,17,x)*(1-smoothstep(43,56,x));
    float2 gaze=eye-float2(side*1.8-1.4,-.7+side*2.5);
    float radial=length(gaze);
    float a=atan2(gaze.y,gaze.x);
    float iris=6.4+side*.84;
    float glass=.04+.105*uneven+.047*sin(74*a+radial)*sin(33*a)+.18*exp(-abs(radial-iris+1.6));
    glass*=smoothstep(3.36,3.9,radial);
    float veins=TenantNoise(float2(a*24,radial*.29)+uneven*.67);
    float sclera=(.61-.34*lid+.11*uneven)*(1-.57*smoothstep(.69,.84,veins));
    glass=lerp(glass,sclera,smoothstep(iris-.15,iris+.42,radial));
    glass+=.9*exp(-length((eye-float2(side>0?2:-3,3))/float2(1.1,.7)));
    glass+=.35*exp(-abs(lid-.86)*43)*step(eye.y,-2);
    flesh=lerp(flesh,glass,1-smoothstep(.82,.94,lid));
    float crease=abs(lid-.99-.053*uneven);
    flesh+=.102*exp(-crease*22)*step(eye.y,0);
    flesh*=1-.49*exp(-abs(lid-1.32-.12*uneven)*13);
    float arch=pow(x/43,2);
    float mid=-58+arch*(15+side*5)+.57*sin(p.x*.28)+motion*1.3;
    float halfWidth=max(.55,8.8*(1-arch)+1.6*motion);
    float gap=(y-mid)/halfWidth;
    float grin=1-smoothstep(42,46,x);
    float lip=abs(y-mid)-halfWidth;
    flesh*=1-.85*grin*exp(-abs(lip)*.42);
    float cell=p.x/(5.35-.015*x)+step(0,-gap)*.51;
    float offset=TenantHash(float2(floor(cell),side));
    float seam=.05+.22*(offset-.5)+.21*arch;
    float2 tooth=float2(abs(frac(cell)-.5)*2,abs(gap-seam));
    float border=pow(tooth.x,4)+pow(1-tooth.y+.19*pow(tooth.x,3),6);
    float enamel=(.69-.47*abs(gap))*(.56+.44*offset)*(.81+.28*pores);
    enamel*=1-smoothstep(.7,1.3,border);
    enamel*=1-smoothstep(26,40,x);
    flesh=lerp(flesh,.006+enamel,grin*(1-smoothstep(-.4,.8,lip)));
    // Lips drawn out into the cheeks, folds either side of the nose.
    float fold=abs(x-16+min(0,y+29)*.91);
    flesh*=1-.46*exp(-fold*.33)*smoothstep(-58,-46,y)*(1-smoothstep(-35,-26,y));
    return saturate(flesh);
}

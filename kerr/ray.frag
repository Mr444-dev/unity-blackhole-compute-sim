#version 430
uniform sampler2D gas;
uniform float angle, scale, phase;
uniform vec2 size;
out vec4 color;
const float a=0.9;


// Inverse radius and cos(theta), differentiated in Mino time.
vec2 acceleration(vec2 x,float A,float K,float B){
    return x*(A+x*vec2(3.*K+2.*B*x.x,-2.*a*a*x.y));
}

void main(){
    vec2 screen=(gl_FragCoord.xy-.5*size)/size.y*scale;
    float mu=cos(angle), l=-screen.x*sin(angle);
    float q=screen.y*screen.y+mu*mu*(screen.x*screen.x-a*a);
    float A=a*a-l*l-q, K=q+(l-a)*(l-a), B=-a*a*q;
    vec2 x=vec2(0,mu), v=vec2(1,screen.y*sin(angle));
    float h=.042/max(3.,length(screen)), phi=0., transmission=1.;
    vec3 light=vec3(0);
    for(int i=0;i<420;i++){
        vec2 f=acceleration(x,A,K,B);
        vec2 mid=x+.5*h*v+.125*h*h*f;
        x+=h*v+.5*h*h*f;
        v+=.5*h*(f+acceleration(x,A,K,B));
        if(x.x<=0. || x.x>=.6964 || transmission<.002)break;
        float u=mid.x;
        phi+=h*(l/max(.0001,1.-mid.y*mid.y)+a*u*(2.-a*l*u)/(1.-2.*u+a*a*u*u));
        if(u<.025 || abs(mid.y)>.8)continue;
        float r=1./u;
        vec2 field=textureLod(gas,vec2(log(r/1.44)/log(40./1.44),.5+.5*mid.y),0.).rg;
        if(field.x<.00001)continue;
        float orbit=1./(r*sqrt(r)+a);
        float shift=sqrt(max(.01,1.-3.*u+2.*a*u*sqrt(u)))/max(.2,1.-l*orbit);
        float spiral=phi-phase*orbit+log(r)*3.;
        float grain=.76+.17*sin(11.*spiral+sin(54.*mid.y))+.14*sin(41.*spiral+4.*r+14.*mid.y)+.11*sin(23.*spiral+8.*r);
        float hot=clamp(field.y*220.,0.,1.);
        float tau=h*r*r*field.x*.21*grain*exp(-230.*mid.y*mid.y)*(1.-smoothstep(10.,28.,r));
        float absorb=1.-exp(-tau);
        vec3 tint=mix(vec3(1.,.28,.055),vec3(.48,.81,1.),hot);
        light+=transmission*absorb*tint*pow(shift,3.)*pow(10.*u,2.)*(1.+hot*2.);
        transmission*=1.-absorb;
    }
    if(x.x<=0.){

        light+=transmission*vec3(.002,.004,.011);
    }
    color=vec4(pow(1.-exp(-light*1.6),vec3(.4545)),1.);
}

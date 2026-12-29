using System;
namespace Overdrive {
internal sealed class Patch {
    public readonly double Drive, Dirt, Gain, Volume, Wet;
    public Patch(int drive,int dirt,int trim,int volume,bool on) {
        Drive=drive*.01; Dirt=dirt*.01; Gain=Math.Pow(10,trim/20.0);
        Volume=volume*.01; Wet=on?1:0;
    }
}
// Constant filters run at 48 kHz. No allocation or coefficient calculation on the audio thread.
internal sealed class Filter {
    readonly double b0,b1,b2,a1,a2;
    double z1,z2;
    public Filter(double hz,double q,double gain=0,bool band=false){
        double w=Math.PI*hz/24000,c=Math.Cos(w),alpha=Math.Sin(w)/(2*q);
        double A=Math.Pow(10,gain/40),inv=1/(1+alpha/A);
        a1=-2*c*inv; a2=(1-alpha/A)*inv;
        if(band){b0=alpha*inv;b1=0;b2=-b0;}
        else if(gain==0){b0=.5*(1-c)*inv;b1=2*b0;b2=b0;}
        else{b0=(1+alpha*A)*inv;b1=a1;b2=(1-alpha*A)*inv;}
    }
    public void Reset(){z1=z2=0;}
    public double Apply(double x){
        double y=x*b0+z1;
        z1=x*b1-y*a1+z2; z2=x*b2-y*a2;
        if(Math.Abs(z1)<1e-22)z1=0;
        if(Math.Abs(z2)<1e-22)z2=0;
        return y;
    }
}
internal sealed class Processor {
    // Emulate a narrow plastic capsule and its mounting cavity, without changing pitch.
    readonly Filter box=new Filter(510,1.32,2.3), edge=new Filter(1850,.83,-3.1);
    readonly Filter cone=new Filter(3350,1.28,2.5), body=new Filter(149,1.16,0,true);
    readonly Filter ceiling=new Filter(7350,1.05), cut=new Filter(8000,.75);
    readonly double[] room=new double[4096];
    int pos,countdown;
    double dc,level,reference=.025,wet,drive,dirt,trim,vol,gate;
    double top,flutter,rumble,plosive,grain,hold,offset,air,post,bass;
    double burst,damage,peak,pressure,grainEnv,smoothed;
    uint seed=0x2373a9u;
    public volatile float Output,Overload;
    bool first=true;
    static double Clamp(double v,double a,double b){return Math.Min(b,Math.Max(v,a));}
    static double Smooth(double v){v=Clamp(v,0,1);return v*v*(3-2*v);}
    double Noise(){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return (int)seed/2147483648.0;}
    public void ClearHistory(){
        Array.Clear(room,0,room.Length);
        box.Reset();edge.Reset();cone.Reset();body.Reset();ceiling.Reset();cut.Reset();
        dc=level=gate=top=flutter=rumble=plosive=grain=hold=offset=air=post=bass=0;
        burst=damage=peak=pressure=grainEnv=smoothed=0;
        Output=Overload=0;
        reference=.025;pos=countdown=0;seed=0x2373a9u;first=true;
    }
    public void Run(float[] x,int n,Patch p) {
        if(first){wet=p.Wet;drive=p.Drive;dirt=p.Dirt;trim=p.Gain;vol=p.Volume;first=false;}
        double op=0;
        for(int i=0;i<n;i++){
            double s=x[i];if(!(s>=-4 && s<=4))s=0;
            wet+=(p.Wet-wet)*.0028;drive+=(p.Drive-drive)*.0015;
            dirt+=(p.Dirt-dirt)*.0015;trim+=(p.Gain-trim)*.0015;vol+=(p.Volume-vol)*.002;
            dc+=.010*(s-dc);
            double a=s-dc,ab=Math.Abs(a);
            level+=(ab-level)*(ab>level?.005:.00044);
            smoothed+=(level-smoothed)*(level>smoothed?.0016:.00052);
            // Pauses cannot crank up the gain. Limit the influence of shouted vowels.
            if(level>.003) {
                double voiced=Clamp(level,.007,.25);
                reference+=(voiced-reference)*(voiced>reference?(level<reference*3.22?.000050:.0000028):.000041);
            }else if(reference>.082) reference+=(.082-reference)*.000022;
            double refLevel=Clamp(reference,.008,.19);
            double rel=smoothed*trim/refLevel;
            double target=Smooth((level*trim-.00054)/.003);
            gate+=(target-gate)*(target>gate?.008:.00021);
            // Separate the ordinary coloration from overload. The latter needs a
            // sustained rise above the talker's baseline, not just a single plosive.
            double stress=rel*(.64+.55*drive);
            double heat=Smooth((stress-1.85)/2.05);
            damage+=(heat-damage)*(heat>damage?.0032:.00034);
            double slam=Smooth((stress-3.1)/2.4)*dirt;
            double r=Noise();
            flutter+=.018*(r-flutter);rumble+=.0085*(r-rumble);
            plosive+=.0085*(rumble-plosive);bass+=.002*(plosive-bass);
            double grit=dirt*damage;
            // A few very short reflections before clipping, no delayed dry mix.
            double reflections=.201*room[(pos-521)&4095]-.134*room[(pos-881)&4095]+.10*room[(pos-1507)&4095]+.07*room[(pos-2255)&4095];
            room[pos]=a;pos=(pos+1)&4095;
            double direct=a+reflections*(.5+drive);
            top+=.46*(direct-top);
            double shaped=cone.Apply(edge.Apply(box.Apply(top)));
            double g=.088*trim/(refLevel*(1+.26*Math.Max(0,rel-1)));
            double v=shaped*g;
            double normal=v*(2.2+7.4*drive);
            // Uneven overload of the preamp and a faint, voice-dependent rattle.
            double soft=Clamp(normal,-.82,.94);
            soft*=1-.145*soft*soft;
            double wobble=body.Apply(r);
            pressure+=(Math.Min(1,rel)-pressure)*.001;
            double bodyTone=(wobble*2.12+(plosive-bass)*1.44)*pressure*dirt;
            double baseTone=soft*.76+Clamp(v,-.36,.36)*.45+bodyTone;
            if(r>.9993 && damage>.25)burst=1;
            burst*=.996;
            double breath=(plosive-bass)*grit*(28+24*slam);
            double pushed=v*(3.7+7.5*drive)+breath;
            pushed*=1+grit*(flutter*3.2-1.14*burst);
            double z=Clamp(pushed,-.8,1.02);
            z*=1-.17*z*z;
            z+=drive*.78*(Clamp(2.3*pushed,-.82,.94)-z);
            z*=1-.72*grit*burst;
            z*=1-slam*Smooth((Math.Abs(plosive-bass)-.003)*55);
            z+=grit*(breath*.95+r*(.125+.20*slam+.38*burst)+flutter*(.65+3.5*slam));
            z=baseTone+(z*.54-baseTone)*damage;
            // Limited resolution on a parallel path keeps the words readable.
            if(--countdown<=0){hold=Math.Round(z*72)/72;countdown=3;}
            grain+=.71*(hold-grain);
            z+=dirt*(.44+.21*damage)*(grain-z);
            grainEnv+=(Math.Abs(z)-grainEnv)*.002;
            z+=dirt*r*Math.Min(.028,.135*grainEnv)*(1-damage);
            offset+=.0046*(z-offset);
            air+=.68*(z-offset-air);post+=.73*(air-post);
            double color=cut.Apply(ceiling.Apply(post))*gate;
            double y=(s*(1-wet)+color*wet)*vol;
            double mag=Math.Abs(y);
            if(mag>.5)y=Math.Sign(y)*(.5+.18*(mag-.5)/(.18+mag-.5));
            x[i]=(float)y;op=Math.Max(op,Math.Abs(y));
        }
        peak=Math.Max(damage*wet,peak*.94);Output=(float)op;Overload=(float)peak;
    }
}
}

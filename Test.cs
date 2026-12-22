using System;
using QuietFacility;

class Test
{
    static void Main()
    {
        if (Score.Investigating(false,true,false) || Score.Investigating(true,false,false) ||
            !Score.Investigating(true,true,false) || !Score.Investigating(false,true,true))
            throw new Exception("Investigation filter");
        var s = new Score();
        void Check(float time, float delta, float volume, float intensity)
        {
            s.Tick(time,delta);
            if (s.Volume != volume || s.Intensity != intensity) throw new Exception("Mismatch at " + time);
        }
        s.Observe(0,false,0,false);
        Check(1,1,0,0);
        s.Observe(1,false,0,true);
        Check(1.5f,.5f,.5f,0);
        Check(2,.5f,1,0);
        s.Observe(2,false,3,false);
        Check(3,1,1,0);
        s.Observe(3,false,4,false);
        Check(4,1,1,1);
        s.Observe(4,false,1,false);
        Check(4.5f,.5f,1,1);
        Check(5.5f,.5f,1,.5f);
        Check(6,.5f,1,0);
        s.Observe(6,true,0,false);
        Check(7,1,1,1);
        s.Observe(7,false,0,false);
        Check(9,1,1,0);
        Check(11,1,.5f,0);
        Check(12,1,0,0);
        // Hub: silent, one alerted character, then calm again.
        s = new Score();
        s.Observe(20,false,0,false);
        Check(20.5f,.5f,0,0);
        s.Observe(21,false,0,true);
        Check(21.5f,.5f,.5f,0);
        Check(24.9f,1,1,0);
        Check(25,1,.5f,0);
        Check(26,1,0,0);
        Console.WriteLine("16 transition checks passed");
    }
}


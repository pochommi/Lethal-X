public static class TestGaze {
 public static void Check(){
    float baseline=0;
    foreach(int fps in new[]{30,60,120,180}){
        var a=new Gaze();var b=new Gaze();var c=new Gaze();
        float peak=0,previous=0;
        for(int i=0;i<fps*5;i++){
            double t=(double)i/fps;
            float angle=350+(float)Math.Min(150,Math.Max(0,t-1)*150);
            a.Step(angle%360,1f/fps,t,8);
            b.Step(350,1f/fps,t,8);
            c.Step(angle,1f/fps,t,8);
            if(Math.Abs(a.Pitch-c.Pitch)>.001 || a.Pitch < -1 || a.Pitch>20 || (i>fps/2 && Math.Abs(a.Pitch-previous)*fps>180))throw new Exception("jump or wrap");
            previous=a.Pitch;
            peak=Math.Max(peak,Math.Abs(a.Pitch-b.Pitch));
            if(i==fps*4 && Math.Abs(a.Pitch-b.Pitch)>.05)throw new Exception("settling");
        }
        if(peak<3 || (baseline>0 && Math.Abs(peak-baseline)>.5))throw new Exception("turn arc");
        baseline=peak;
        Console.WriteLine(fps+" fps, peak bend "+peak);
    }
 }
}


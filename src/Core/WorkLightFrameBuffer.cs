using System;
namespace PayNSprayOverhaul {
    // Publish a complete immutable frame. Rendering never sees a cleared or partial rebuild.
    internal sealed class WorkLightFrameBuffer {
        private sealed class Frame {
            public readonly int Episode;
            public readonly float[][] Points;
            public Frame(int episode,float[][] points){Episode=episode;Points=points;}
        }
        private static readonly Frame Empty=new Frame(-1,new float[0][]);
        private volatile Frame current=Empty;
        public bool HasPoints {get{return current.Points.Length!=0;}}
        public void Publish(int episode,float[][] points){
            if(points.Length==0){Clear();return;}
            var copy=new float[points.Length][];
            for(int i=0;i<points.Length;i++)copy[i]=(float[])points[i].Clone();
            current=new Frame(episode,copy);
        }
        public void Clear(){current=Empty;}
        public void Draw(int episode,float x,float y,float z,Action<float,float,float> draw){
            var frame=current;
            if(frame.Episode!=episode)return;
            foreach(var p in frame.Points){
                float dx=x-p[0],dy=y-p[1];
                if(dx*dx+dy*dy<=40f*40f && Math.Abs(z-p[2])<=10f)draw(p[0],p[1],p[2]);
            }
        }
    }
}

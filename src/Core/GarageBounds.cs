using System;
namespace PayNSprayOverhaul {
    internal sealed class GarageBounds {
        public readonly float MinX,MaxX,MinY,MaxY,Floor,Ceiling;
        public float X {get{return (MinX+MaxX)*0.5f;}}
        public float Y {get{return (MinY+MaxY)*0.5f;}}
        public bool Matches(float minX,float maxX,float minY,float maxY,float floor,float ceiling){
            return Math.Abs(minX-MinX)<0.03f && Math.Abs(maxX-MaxX)<0.03f && Math.Abs(minY-MinY)<0.03f && Math.Abs(maxY-MaxY)<0.03f && Math.Abs(floor-Floor)<0.03f && Math.Abs(ceiling-Ceiling)<0.03f;
        }
        public GarageBounds(float minX,float maxX,float minY,float maxY,float floor,float ceiling) {
            if(!(maxX>minX && maxY>minY && ceiling>floor))throw new ArgumentException("Invalid garage bounds");
            MinX=minX;MaxX=maxX;MinY=minY;MaxY=maxY;Floor=floor;Ceiling=ceiling;
        }
        public bool ClearOutside(float x,float y){return x<MinX-3 || x>MaxX+3 || y<MinY-3 || y>MaxY+3;}
        public float[] ClampCamera(float x,float y,float z) {
            return new[]{Math.Max(MinX+0.8f,Math.Min(MaxX-0.8f,x)),Math.Max(MinY+0.8f,Math.Min(MaxY-0.8f,y)),
                Math.Max(Floor+2f,Math.Min(Ceiling-0.7f,z))};
        }
        public float[] ExitNormal(float outsideX,float outsideY) {
            float[] distances={Math.Abs(outsideX-MinX),Math.Abs(outsideX-MaxX),Math.Abs(outsideY-MinY),Math.Abs(outsideY-MaxY)};
            int side=0;for(int i=1;i<4;i++)if(distances[i]<distances[side])side=i;
            return side==0?new[]{-1f,0f}:side==1?new[]{1f,0f}:side==2?new[]{0f,-1f}:new[]{0f,1f};
        }
        public float[] ExitPosition(float outsideX,float outsideY) {
            float[] n=ExitNormal(outsideX,outsideY);
            return new[]{X+n[0]*((MaxX-MinX)*0.5f+18),Y+n[1]*((MaxY-MinY)*0.5f+18),Floor+4.3f};
        }
        public float[] ExitTarget(float outsideX,float outsideY) {
            float[] n=ExitNormal(outsideX,outsideY);
            return new[]{X+n[0]*(MaxX-MinX)*0.4f,Y+n[1]*(MaxY-MinY)*0.4f,Floor+1.8f};
        }
    }
    internal sealed class ServiceSlot {
        public string Owner {get;private set;}
        public bool TryEnter(string id){if(Owner!=null && Owner!=id)return false;Owner=id;return true;}
        public void Release(string id){if(Owner==id)Owner=null;}
    }
}

using System;
namespace PayNSprayOverhaul {
    internal static class GarageWorkLightLayout {
        public static readonly float[][] Empty=new float[0][];
        public static bool Supported(string id){return id=="Bs3RS" || id=="NJ1PnS" || id=="NJ3PNS";}
        public static bool InRange(string id,GarageBounds b,float x,float y,float z){
            float dx=x-b.X,dy=y-b.Y;
            return Supported(id) && dx*dx+dy*dy<=35f*35f && Math.Abs(z-(b.Floor+1.5f))<=8f;
        }
        public static float[][] Points(string id,GarageBounds b,float x,float y,float z){
            if(!InRange(id,b,x,y,z))return Empty;
            // Stagger low overhead lights to fill both flanks instead of mostly lighting the ceiling.
            float ox=0,oy=0;
            if(b.MaxX-b.MinX>b.MaxY-b.MinY){ox=(b.MaxX-b.MinX)*0.18f;oy=Math.Min(0.9f,(b.MaxY-b.MinY)*0.2f);}
            else {oy=(b.MaxY-b.MinY)*0.18f;ox=Math.Min(0.9f,(b.MaxX-b.MinX)*0.2f);}
            float height=Math.Min(b.Ceiling-0.8f,b.Floor+2.6f);
            return new[]{new[]{b.X-ox,b.Y-oy,height},new[]{b.X+ox,b.Y+oy,height}};
        }
    }
}

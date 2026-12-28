using System;
using System.Drawing;
using GTA;
namespace PayNSprayOverhaul {
    internal static class ShopStyle {
        public static readonly Color Ink=Color.FromArgb(235,12,14,16),Muted=Color.FromArgb(170,174,178),Amber=Color.FromArgb(230,180,76);
        private static float cachedScale;
        private static GTA.Font title,body,small;
        public static float Scale {get{return Math.Max(.75f,Math.Min(Game.Resolution.Width/1920f,Game.Resolution.Height/1080f));}}
        private static void Fonts(float s) {
            if(title!=null && Math.Abs(s-cachedScale)<0.01f)return;
            if(title!=null){title.Dispose();body.Dispose();small.Dispose();}
            cachedScale=s;title=new GTA.Font("Arial",26*s,FontScaling.Pixel,true,false);
            body=new GTA.Font("Arial",18*s,FontScaling.Pixel,true,false);small=new GTA.Font("Arial",18*s,FontScaling.Pixel,true,false);
            title.Effect=GTA.FontEffect.None;body.Effect=GTA.FontEffect.None;small.Effect=GTA.FontEffect.None;
        }
        public static void Text(GTA.Graphics g,string text,float x,float y,float width,float height,Color color,int size=1,GTA.TextAlignment alignment=GTA.TextAlignment.Left) {
            Fonts(Scale);g.DrawText(text ?? "",new RectangleF(x,y,width,height),alignment|GTA.TextAlignment.WordBreak,color,size==2?title:size==0?small:body);
        }
        public static void Header(GTA.Graphics g,float x,float y,float w,float s,string subtitle) {
            g.DrawRectangle(new RectangleF(x,y,w,90*s),Ink);g.DrawRectangle(new RectangleF(x,y,4*s,90*s),Amber);
            Text(g,"PAY 'N' SPRAY",x+18*s,y+14*s,w-30*s,36*s,Color.White,2);
            Text(g,subtitle,x+19*s,y+55*s,w-34*s,24*s,Muted,0);
        }
        public static void Message(GTA.Graphics g,string text,float x,float y,float w,float s) {
            g.DrawRectangle(new RectangleF(x,y,w,96*s),Color.FromArgb(235,27,29,31));
            g.DrawRectangle(new RectangleF(x,y,w,1*s),Color.FromArgb(90,90,94));
            if(text=="Repair your vehicle before respraying.") {
                Text(g,"REPAIR REQUIRED",x+18*s,y+12*s,w-36*s,24*s,Amber,0);
                Text(g,text,x+18*s,y+39*s,w-36*s,52*s,Color.White,0);
            }else Text(g,text,x+18*s,y+16*s,w-36*s,76*s,Amber,0);
        }
        public static void Footer(GTA.Graphics g,float x,float y,float w,float s,string navigation,string confirm) {
            g.DrawRectangle(new RectangleF(x,y,w,100*s),Ink);
            Text(g,navigation,x+18*s,y+10*s,w-36*s,26*s,Color.White,0);
            Text(g,confirm,x+18*s,y+38*s,w-36*s,26*s,Color.White,0);
            Text(g,"Pad: D-pad / A / B",x+18*s,y+66*s,w-36*s,26*s,Muted,0);
        }
        public static void DrawNotice(GTA.Graphics g,string text) {
            FontScaling previous=g.Scaling;try{g.Scaling=FontScaling.Pixel;float s=Scale,x=Game.Resolution.Width*.04f,y=Game.Resolution.Height*.16f,w=400*s;Header(g,x,y,w,s,"SERVICE UNAVAILABLE");Message(g,text,x,y+90*s,w,s);}finally{g.Scaling=previous;}
        }
        public static string PaintStatus(string status) {
            if(status=="Purchased")return "New paint applied. Your vehicle is ready.";
            if(status=="Preview only")return "Preview - confirm to purchase this paint.";
            if(status=="Current paint" || (status!=null && status.StartsWith("Already current")))return "This is your current paint.";
            if(status=="Insufficient funds")return "You do not have enough money.";
            if(status!=null && status.Contains("clearing wanted"))return "Paint applied. Clearing wanted level...";
            return status ?? "Select a factory paint combination.";
        }
    }
}

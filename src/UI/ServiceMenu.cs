using System.Drawing;
using GTA;
namespace PayNSprayOverhaul {
    internal static class ServiceMenu {
        public static void Draw(GTA.Graphics g,ServiceSession visit,bool showControlHints) {
            FontScaling previous=g.Scaling;
            try {
                g.Scaling=FontScaling.Pixel;float s=ShopStyle.Scale,x=Game.Resolution.Width*.04f,y=Game.Resolution.Height*.16f,w=400*s;
                ShopStyle.Header(g,x,y,w,s,"VEHICLE SERVICES");
                string[] names={"Repair","Respray","Custom Respray","Exit"};
                string[] costs={visit.RepairAttempted?(visit.RepairCompleted?"DONE":"-"):!visit.RepairNeeded?"DONE":"$"+visit.RepairPrice,
                    visit.Paint==null || visit.Paint.Presets.Count==0?"N/A":"$"+visit.Paint.FactoryQuote,
                    visit.Paint==null || !visit.Paint.CustomAvailable?"N/A":"$"+visit.Paint.CustomQuote,""};
                for(int i=0;i<4;i++) {
                    float row=y+(90+i*49)*s;bool selected=i==visit.MenuIndex;
                    g.DrawRectangle(new RectangleF(x,row,w,49*s),selected?Color.FromArgb(235,235,233):ShopStyle.Ink);
                    Color color=selected?Color.FromArgb(20,22,24):Color.White;
                    if(i==0 && (visit.RepairAttempted || !visit.RepairNeeded))color=selected?Color.FromArgb(100,100,100):ShopStyle.Muted;
                    ShopStyle.Text(g,names[i],x+18*s,row+13*s,w-100*s,30*s,color);
                    ShopStyle.Text(g,costs[i],x+w-100*s,row+13*s,82*s,30*s,color,1,GTA.TextAlignment.Right);
                }
                ShopStyle.Message(g,visit.Message,x,y+286*s,w,s);
                if(showControlHints)ShopStyle.Footer(g,x,y+382*s,w,s,"Up/Down: Select","Enter: Confirm   Backspace: Exit");
            }finally {g.Scaling=previous;}
        }
    }
}

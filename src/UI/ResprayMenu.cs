using System.Drawing;
using GTA;
namespace PayNSprayOverhaul {
    internal static class ResprayMenu {
        public static void Draw(GTA.Graphics g,ResprayService paint,PaintPalette palette,bool showControlHints) {
            if(paint==null || !paint.Active)return;FontScaling previous=g.Scaling;
            if(paint.IsCustom){DrawCustom(g,paint,palette,showControlHints);return;}
            try {
                g.Scaling=FontScaling.Pixel;float s=ShopStyle.Scale,x=Game.Resolution.Width*.04f,y=Game.Resolution.Height*.16f,w=400*s;
                ShopStyle.Header(g,x,y,w,s,"FACTORY PAINT");
                g.DrawRectangle(new RectangleF(x,y+90*s,w,102*s),ShopStyle.Ink);
                ShopStyle.Text(g,"PAINT "+(paint.Index+1)+" / "+paint.Presets.Count,x+18*s,y+103*s,210*s,28*s,Color.White);
                ShopStyle.Text(g,"$"+paint.Price,x+w-100*s,y+103*s,82*s,28*s,ShopStyle.Amber,1,GTA.TextAlignment.Right);
                for(int i=0;i<4;i++) {
                    int[] rgb=palette.Rgb[paint.Selected.Colors[i]];
                    g.DrawRectangle(new RectangleF(x+(18+i*81)*s,y+146*s,72*s,30*s),Color.FromArgb(rgb[0],rgb[1],rgb[2]));
                }
                ShopStyle.Message(g,ShopStyle.PaintStatus(paint.Status),x,y+192*s,w,s);
                if(showControlHints)ShopStyle.Footer(g,x,y+288*s,w,s,"Left/Right: Preview","Enter: Buy   Backspace: Back");
            }finally {g.Scaling=previous;}
        }
        private static void DrawCustom(GTA.Graphics g,ResprayService paint,PaintPalette palette,bool showControlHints) {
            FontScaling previous=g.Scaling;
            try {
                g.Scaling=FontScaling.Pixel;float s=ShopStyle.Scale,x=Game.Resolution.Width*.04f,y=Game.Resolution.Height*.16f,w=440*s;
                ShopStyle.Header(g,x,y,w,s,"CUSTOM PAINT - $"+paint.Price);
                string[] channels={"PRIMARY","SECONDARY","SPECULAR","ADDITIONAL"};
                int[] colors=paint.Selected.Colors;
                for(int i=0;i<4;i++) {
                    float row=y+(90+76*i)*s;bool selected=i==paint.Channel;
                    g.DrawRectangle(new RectangleF(x,row,w,76*s),selected?Color.FromArgb(235,235,233):ShopStyle.Ink);
                    Color text=selected?Color.FromArgb(20,22,24):Color.White;
                    ShopStyle.Text(g,channels[i],x+18*s,row+6*s,w-90*s,25*s,text,0);
                    ShopStyle.Text(g,"#"+colors[i]+"  "+palette.ColorName(colors[i]),x+18*s,row+31*s,w-90*s,44*s,text,0);
                    int[] rgb;Color swatch=palette.Rgb.TryGetValue(colors[i],out rgb)?Color.FromArgb(rgb[0],rgb[1],rgb[2]):Color.Gray;
                    g.DrawRectangle(new RectangleF(x+w-60*s,row+16*s,42*s,38*s),swatch);
                }
                ShopStyle.Message(g,ShopStyle.PaintStatus(paint.Status),x,y+394*s,w,s);
                if(showControlHints)ShopStyle.Footer(g,x,y+490*s,w,s,"Up/Down: Channel | Left/Right: Color","Enter: Buy   Backspace: Back");
            }finally{g.Scaling=previous;}
        }
    }
}

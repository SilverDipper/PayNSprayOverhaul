using System.Drawing;
namespace PayNSprayOverhaul {
    internal static class ResprayMenu {
        private static readonly string[] Channels={"Primary","Secondary","Specular","Additional"};
        private static Color Swatch(PaintPalette palette,int id){
            int[] rgb;
            return palette.Rgb.TryGetValue(id,out rgb)?Color.FromArgb(rgb[0],rgb[1],rgb[2]):Color.Gray;
        }
        public static void Draw(WorkshopCanvas g,ResprayService paint,PaintPalette palette,bool showControlHints) {
            if(paint==null || !paint.Active)return;
            int[] colors=paint.Selected.Colors;
            const float width=ShopStyle.Width;
            float x=g.Left,y=g.Top+86;
            ShopStyle.Header(g,paint.IsCustom?"CUSTOM RESPRAY":"FACTORY PAINT");
            g.Price("$"+paint.Price,x+width-16,g.Top+47,ShopStyle.Paper);
            string hints;
            if(!paint.IsCustom){
                g.Box(x,y,width,96,ShopStyle.Ink);
                g.Label("<  PAINT  "+(paint.Index+1)+" / "+paint.Presets.Count+"  >",x+16,y+8,width-32,ShopStyle.Paper);
                for(int i=0;i<4;i++)g.Box(x+16+110*i,y+48,102,34,Swatch(palette,colors[i]));
                y+=96;
                hints="Left/Right: preview   Enter/A: buy\nBackspace/B: back";
            }else{
                for(int i=0;i<4;i++){
                    bool selected=i==paint.Channel;
                    g.Box(x,y,width,ShopStyle.Row,selected?ShopStyle.Gold:ShopStyle.Ink);
                    g.Label(Channels[i]+"   #"+colors[i]+"   "+palette.ColorName(colors[i]),x+16,y+8,width-88,
                        selected?Color.Black:ShopStyle.Paper);
                    g.Box(x+width-60,y+3,44,40,Swatch(palette,colors[i]));
                    y+=ShopStyle.Row;
                }
                hints="Up/Down: channel   Left/Right: color\nEnter/A: buy   Backspace/B: back";
            }
            ShopStyle.Footer(g,y,ShopStyle.PaintStatus(paint.Status),showControlHints?hints:null);
        }
    }
}

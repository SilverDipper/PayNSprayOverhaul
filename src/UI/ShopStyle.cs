// Adapted from SilverDipper's Brucie Autos 1.2 (CC BY-NC-SA 4.0).
using System;
using System.Drawing;

namespace PayNSprayOverhaul {
    internal static class ShopStyle {
        internal static readonly Color Ink=Color.FromArgb(224,10,13,14);
        internal static readonly Color Gold=Color.FromArgb(243,182,73);
        internal static readonly Color Paper=Color.FromArgb(245,245,235);
        internal const float Width=464,Row=46;

        internal static void Header(WorkshopCanvas g,string section){
            g.Box(g.Left,g.Top,Width,86,Ink);
            g.Label("PAY 'N' SPRAY",g.Left+16,g.Top+7,Width-32,Paper,1.32f);
            g.Label(section,g.Left+16,g.Top+48,Width-164,Gold,.93f);
            g.Box(g.Left,g.Top+83,Width,3,Gold);
        }

        internal static void Item(WorkshopCanvas g,int index,bool selected,string label,string value){
            float x=g.Left,y=g.Top+86+Row*index;
            Color text=selected?Color.Black:Paper;
            g.Box(x,y,Width,Row,selected?Gold:Ink);
            float space=String.IsNullOrEmpty(value)?Width-32:Width-174;
            g.Label(label,x+16,y+8,space,text,1f);
            g.Price(value,x+Width-16,y+8,text);
        }

        internal static void Footer(WorkshopCanvas g,float y,string status,string hints){
            float h=String.IsNullOrEmpty(status)?0:44;
            if(!String.IsNullOrEmpty(hints))h+=16+30*hints.Split('\n').Length;
            if(h==0)return;
            g.Box(g.Left,y,Width,h,Ink);
            if(!String.IsNullOrEmpty(status))g.Label(status,g.Left+16,y+8,Width-32,Gold,.91f);
            if(!String.IsNullOrEmpty(hints)){
                float lineY=y+(String.IsNullOrEmpty(status)?8:44);
                foreach(string line in hints.Split('\n')){
                    g.Label(line,g.Left+16,lineY,Width-32,Paper,.9f);
                    lineY+=30;
                }
            }
        }

        public static void DrawNotice(WorkshopCanvas g,string message){
            Header(g,"SERVICE UNAVAILABLE");
            Footer(g,g.Top+86,message,null);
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

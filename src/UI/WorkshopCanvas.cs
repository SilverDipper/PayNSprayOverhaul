// Adapted from SilverDipper's Brucie Autos 1.2 (CC BY-NC-SA 4.0).
using System;
using System.Drawing;
using GTA.Native;

namespace PayNSprayOverhaul {
    // Submit both layers to IV's HUD. A Direct3D panel would cover native text.
    internal sealed class WorkshopCanvas {
        private readonly float width,height;
        public readonly float Scale,Left,Top,Center,Bottom;
        public WorkshopCanvas(Size size){
            width=size.Width;height=size.Height;
            Scale=Math.Min(width/1920f,height/1080f);
            Left=width*.04f/Scale;Top=height*.075f/Scale;
            Center=width*.5f/Scale;Bottom=height*.92f/Scale;
        }
        public void Box(float x,float y,float w,float h,Color color){
            DrawRectangle(new RectangleF(x*Scale,y*Scale,w*Scale,h*Scale),color);
        }
        public void Label(string text,float x,float y,float span,Color color,float factor=1f){
            Text(text,x,y,span,color,factor,false);
        }
        public void Price(string text,float right,float y,Color color,float span=132){
            Text(text,right-span,y,span,color,1f,true);
        }

        public void DrawRectangle(RectangleF r,Color c){
            Function.Call("DRAW_RECT",(r.X+r.Width*.5f)/width,(r.Y+r.Height*.5f)/height,
                r.Width/width,r.Height/height,(int)c.R,(int)c.G,(int)c.B,(int)c.A);
        }

        // Only accessed by the script HUD. Cache native widths at the base scale.
        private static readonly System.Collections.Generic.Dictionary<string,float> widths=new System.Collections.Generic.Dictionary<string,float>();
        private static float measuredWidth,measuredHeight;
        private static bool measurementFailed;
        private void SetSize(float factor){
            float pixels=.31f*1080f*Scale*factor;
            Function.Call("SET_TEXT_SCALE",pixels/width,pixels/height);
        }
        private float Measure(string literal){
            if(width!=measuredWidth||height!=measuredHeight||widths.Count>=512){
                widths.Clear();measuredWidth=width;measuredHeight=height;
            }
            float units;
            if(widths.TryGetValue(literal,out units))return units;
            float estimate=0;
            foreach(char ch in literal)estimate+=Advance(ch);
            units=estimate;
            if(!measurementFailed){
                try {
                    SetSize(1);
                    Function.Call("SET_TEXT_WRAP",0f,1f);
                    float measured=Function.Call<float>("GET_STRING_WIDTH_WITH_STRING","STRING",literal)*width/Scale;
                    if(measured>estimate*.3f&&measured<estimate*2.5f)units=measured;
                }catch(Exception){measurementFailed=true;}
            }
            widths[literal]=units;
            return units;
        }
        // Fallback for a missing or invalid measurement.
        private static float Advance(char ch){
            if(ch>127)return 24;
            if(" .,:;'!|ilI".IndexOf(ch)>=0)return 6;
            if("MWmw@%".IndexOf(ch)>=0)return 19;
            if("fjrt()[]/".IndexOf(ch)>=0)return 9;
            return Char.IsUpper(ch)?15:12;
        }
        private void Text(string value,float x,float y,float span,Color c,float factor,bool right){
            if(String.IsNullOrEmpty(value))return;
            string literal=value.Replace("~","-").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
            Function.Call("SET_TEXT_FONT",0);
            Function.Call("SET_TEXT_PROPORTIONAL",true);
            float fit=Math.Min(factor,(span-4)*.96f/Measure(literal));
            y+=(factor-fit)*14;
            SetSize(fit);
            Function.Call("SET_TEXT_COLOUR",(int)c.R,(int)c.G,(int)c.B,(int)c.A);
            // Use the physical screen edge as the wrap boundary, independent
            // of the fitted column. Right-aligned text is anchored by wrap end.
            Function.Call("SET_TEXT_WRAP",0f,right?(x+span)*Scale/width:1f);
            Function.Call("SET_TEXT_CENTRE",false);
            Function.Call("SET_TEXT_BACKGROUND",false);
            Function.Call("SET_TEXT_DROPSHADOW",0,0,0,0,0);
            Function.Call("SET_TEXT_RIGHT_JUSTIFY",right);
            try {Function.Call("DISPLAY_TEXT_WITH_LITERAL_STRING",x*Scale/width,y*Scale/height,"STRING",literal);}
            finally {if(right)Function.Call("SET_TEXT_RIGHT_JUSTIFY",false);}
        }
    }
}

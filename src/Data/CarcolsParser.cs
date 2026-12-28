using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PayNSprayOverhaul {
    internal sealed class PaintPreset {
        public readonly int[] Colors;
        public PaintPreset(int a,int b,int c,int d){Colors=new[]{a,b,c,d};}
        public bool Matches(int[] other){if(other==null || other.Length!=4)return false;for(int i=0;i<4;i++)if(Colors[i]!=other[i])return false;return true;}
        public override string ToString(){return String.Join(",",Colors);}
    }
    internal sealed class PaintPalette {
        public readonly Dictionary<int,int[]> Rgb=new Dictionary<int,int[]>();
        public readonly Dictionary<int,string> Names=new Dictionary<int,string>();
        public string ColorName(int index){string name;return Names.TryGetValue(index,out name)?name:"Color "+index;}
        public readonly Dictionary<string,List<PaintPreset>> Models=new Dictionary<string,List<PaintPreset>>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Warnings=new List<string>();
        public int NextColorIndex;
        public List<PaintPreset> Find(string model){List<PaintPreset> list;return Models.TryGetValue(model,out list)?list:new List<PaintPreset>();}
    }
    internal static class CarcolsParser {
        public static PaintPalette Parse(TextReader reader,PaintPalette inherited=null) {
            var result=new PaintPalette();string section="",raw;int color=inherited==null?0:inherited.NextColorIndex,line=0;
            if(inherited!=null) {
                foreach(var pair in inherited.Rgb)result.Rgb[pair.Key]=(int[])pair.Value.Clone();
                foreach(var pair in inherited.Names)result.Names[pair.Key]=pair.Value;
                foreach(var pair in inherited.Models)result.Models[pair.Key]=new List<PaintPreset>(pair.Value);
            }
            while((raw=reader.ReadLine())!=null) {
                line++;int cut=raw.Length;
                foreach(string marker in new[]{"#",";","//"}){int at=raw.IndexOf(marker,StringComparison.Ordinal);if(at>=0)cut=Math.Min(cut,at);}
                string text=raw.Substring(0,cut).Trim();if(text.Length==0)continue;
                string lower=text.ToLowerInvariant();
                if(lower=="col" || lower=="car3" || lower=="car4" || lower=="end"){section=lower=="end"?"":lower;continue;}
                string[] parts=Regex.Split(text.TrimEnd(',',' ','\t'),@"[\s,]+");
                if(section=="col") {
                    int index=color++;int r,g,b;
                    if(parts.Length>=3 && Int32.TryParse(parts[0],out r) && Int32.TryParse(parts[1],out g) && Int32.TryParse(parts[2],out b) &&
                        r>=0 && r<=255 && g>=0 && g<=255 && b>=0 && b<=255 && index<196) {
                        result.Rgb[index]=new[]{r,g,b};
                        string name=cut<raw.Length?Regex.Replace(raw.Substring(cut).TrimStart('#',';','/',' ','\t'),@"^\d+\s*[:\-]?\s*","").Trim():"";
                        if(name.Length==0 && parts.Length>=5)name=(parts[3]=="-"?"":parts[3]+" ")+parts[4];
                        if(name.Length>0)result.Names[index]=name;
                    }
                    else result.Warnings.Add("Invalid palette row "+line+" (slot retained)");
                } else if(section=="car3" || section=="car4") {
                    int width=section=="car3"?3:4;
                    if(parts.Length<2 || !Regex.IsMatch(parts[0],@"^[A-Za-z0-9_]+$"))continue;
                    var list=new List<PaintPreset>();result.Models[parts[0]]=list;
                    if((parts.Length-1)%width!=0)result.Warnings.Add("Incomplete trailing preset at row "+line);
                    for(int at=1;at+width<=parts.Length && at<=24*width;at+=width) {
                        int[] values=new int[4];bool valid=true;
                        for(int j=0;j<width;j++)if(!Int32.TryParse(parts[at+j],out values[j]) || values[j]<0 || values[j]>=196)valid=false;
                        if(!valid){result.Warnings.Add("Invalid preset at row "+line);continue;}
                        var preset=new PaintPreset(values[0],values[1],values[2],values[3]);
                        if(!list.Exists(p=>p.Matches(preset.Colors)))list.Add(preset);
                    }
                }
            }
            result.NextColorIndex=color;
            foreach(var pair in result.Models)pair.Value.RemoveAll(p=>Array.Exists(p.Colors,c=>!result.Rgb.ContainsKey(c)));
            return result;
        }
    }
}

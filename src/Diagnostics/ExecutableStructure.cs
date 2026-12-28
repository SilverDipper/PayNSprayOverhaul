using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    // Validates the bytes that define our contracts, not a whole-file identity.
    // All RVAs are derived from this image. No runtime function is invoked here.
    internal sealed class ExecutableStructure {
        private sealed class Section {public uint Rva,Size,Raw,RawSize,Flags;}
        private sealed class Proof {public uint Rva;public int Size;}
        private readonly List<Section> sections=new List<Section>();
        private readonly List<uint> relocations=new List<uint>();
        private readonly List<Proof> proofs=new List<Proof>();
        public readonly byte[] Image;
        public readonly uint PreferredBase,ImageSize,DeclaredImageSize;
        public ExecutableStructure(byte[] image){
            Image=image;if(image==null)throw new InvalidOperationException("Missing PE image");
            Range(0,0x40);if(U16(0)!=0x5a4d)throw new InvalidOperationException("Missing DOS header");
            uint ptr=U(0x3c);if(ptr>Int32.MaxValue)throw new InvalidOperationException("Invalid PE header");
            int pe=(int)ptr;Range(pe,24);
            if(U(pe)!=0x4550 || U16(pe+4)!=0x14c)throw new InvalidOperationException("Expected x86 PE");
            int count=U16(pe+6),optional=pe+24,size=U16(pe+20);
            if(count<1 || count>96 || size<0xe0)throw new InvalidOperationException("Invalid PE sections/options");
            Range(optional,size);if(U16(optional)!=0x10b)throw new InvalidOperationException("Expected PE32");
            PreferredBase=U(optional+28);DeclaredImageSize=U(optional+56);uint alignment=U(optional+32);
            if(alignment<0x200 || alignment>0x10000 || (alignment&(alignment-1))!=0)throw new InvalidOperationException("Invalid PE section alignment");
            ImageSize=checked((DeclaredImageSize+alignment-1)&~(alignment-1));
            if(PreferredBase<0x10000 || DeclaredImageSize<0x1000 || ImageSize>0x40000000 || (ulong)PreferredBase+ImageSize>0x100000000UL)throw new InvalidOperationException("Invalid PE image range");
            int start=optional+size;Range(start,count*40);
            for(int i=0;i<count;i++){
                int h=start+i*40;var s=new Section{Rva=U(h+12),Size=Math.Max(U(h+8),U(h+16)),Raw=U(h+20),RawSize=U(h+16),Flags=U(h+36)};
                if((ulong)s.Rva+s.Size>ImageSize || s.Raw>Int32.MaxValue || s.RawSize>Int32.MaxValue)throw new InvalidOperationException("PE section out of bounds");
                if(s.RawSize>0)Range((int)s.Raw,(int)s.RawSize);
                foreach(var old in sections)if((s.Size>0 && old.Size>0 && (ulong)s.Rva< (ulong)old.Rva+old.Size && (ulong)old.Rva<(ulong)s.Rva+s.Size) ||
                    (s.RawSize>0 && old.RawSize>0 && (ulong)s.Raw<(ulong)old.Raw+old.RawSize && (ulong)old.Raw<(ulong)s.Raw+s.RawSize))throw new InvalidOperationException("Overlapping PE sections");
                sections.Add(s);
            }
            if(U(optional+92)>5){
                uint rva=U(optional+96+5*8),length=U(optional+100+5*8);
                if((rva==0)!=(length==0))throw new InvalidOperationException("Invalid relocation directory");
                if(length>0){
                    int at=Offset(rva,checked((int)length)),end=checked(at+(int)length);var seen=new HashSet<uint>();
                    while(at<end){
                        if(end-at<8)throw new InvalidOperationException("Truncated relocations");
                        uint page=U(at),block=U(at+4);if(block<8 || (block&1)!=0 || block>end-at)throw new InvalidOperationException("Invalid relocation block");
                        for(int x=at+8;x<at+block;x+=2){int item=U16(x),kind=item>>12;if(kind==0)continue;if(kind!=3)throw new InvalidOperationException("Unsupported PE relocation kind");
                            uint target=checked(page+(uint)(item&0xfff));if(!Contains(target,4,0x40000000) || !seen.Add(target))throw new InvalidOperationException("Invalid/duplicate relocation");relocations.Add(target);}
                        at=checked(at+(int)block);
                    }
                }
            }
        }
        private void Range(int at,int size){if(at<0 || size<0 || at>Image.Length-size)throw new InvalidOperationException("Truncated PE image");}
        public uint U(int at){Range(at,4);return BitConverter.ToUInt32(Image,at);}
        private ushort U16(int at){Range(at,2);return BitConverter.ToUInt16(Image,at);}
        public bool Contains(uint rva,int size,uint flags){
            if(size<0 || (ulong)rva+(uint)size>ImageSize)return false;
            foreach(var s in sections)if(rva>=s.Rva && (ulong)rva+(uint)size<=(ulong)s.Rva+s.Size && (s.Flags&flags)==flags)return true;
            return false;
        }
        public void Data(uint rva,int size){if(!Contains(rva,size,0xc0000000) || Contains(rva,size,0x20000000))throw new InvalidOperationException("Expected writable non-code image data");}
        public int Offset(uint rva,int size){
            if(size<0)throw new InvalidOperationException("Invalid RVA size");
            foreach(var s in sections)if(rva>=s.Rva && (ulong)rva+(uint)size<=(ulong)s.Rva+s.RawSize){long at=(long)s.Raw+rva-s.Rva;if(at>Int32.MaxValue)break;Range((int)at,size);return (int)at;}
            throw new InvalidOperationException("RVA not file-backed");
        }
        public uint Rva(uint va){if(va<PreferredBase || (ulong)va>= (ulong)PreferredBase+ImageSize)throw new InvalidOperationException("VA outside image");return va-PreferredBase;}
        public uint AtOffset(int offset){foreach(var s in sections)if(offset>=s.Raw && (ulong)offset<(ulong)s.Raw+s.RawSize)return checked(s.Rva+(uint)offset-s.Raw);throw new InvalidOperationException("File offset outside section");}
        public byte[] Code(uint rva,int size){
            if(!Contains(rva,size,0x60000000))throw new InvalidOperationException("Expected readable executable code");
            int at=Offset(rva,size);var b=new byte[size];Array.Copy(Image,at,b,0,size);return b;
        }
        public byte[] Prove(uint rva,int size){var b=Code(rva,size);proofs.Add(new Proof{Rva=rva,Size=size});return b;}
        public uint Call(uint from,int offset){var code=Code(from,offset+5);if(code[offset]!=0xe8 && code[offset]!=0xe9)throw new InvalidOperationException("Expected relative call/jump");
            long target=(long)from+offset+5+BitConverter.ToInt32(code,offset+1);if(target<0 || target>UInt32.MaxValue)throw new InvalidOperationException("Relative target overflow");Code((uint)target,1);return (uint)target;}
        public uint Native(uint hash){try{return NativeRegistrationLocator.HandlerRva(Image,hash);}catch(Exception e){throw new InvalidOperationException("Native 0x"+hash.ToString("X8")+": "+e.Message);}}
        public static ExecutableStructure CaptureLoaded(byte[] file,uint loadBase,uint moduleSize,Func<uint,int,byte[]> read){
            var layout=new ExecutableStructure(file);
            if((moduleSize!=layout.ImageSize && moduleSize!=layout.DeclaredImageSize) || loadBase<0x10000 || (ulong)loadBase+moduleSize>0x100000000UL)throw new InvalidOperationException("Loaded image range mismatch");
            int pe=(int)layout.U(0x3c),headerEnd=pe+24+BitConverter.ToUInt16(file,pe+20)+BitConverter.ToUInt16(file,pe+6)*40;
            if(headerEnd>0x10000 || (uint)headerEnd>moduleSize)throw new InvalidOperationException("Unsupported loaded headers");
            byte[] headers=read(loadBase,headerEnd);if(headers==null || headers.Length!=headerEnd)throw new InvalidOperationException("Loaded headers unreadable");
            // Header identity fields may differ; architecture and section contracts may not.
            int sectionStart=pe+24+BitConverter.ToUInt16(file,pe+20);
            var ranges=new List<int[]>{new[]{0,2},new[]{0x3c,4},new[]{pe,8},new[]{pe+20,2},new[]{pe+24,2},new[]{pe+24+32,4},new[]{pe+24+56,4}};
            for(int at=sectionStart;at<headerEnd;at+=40){ranges.Add(new[]{at+8,16});ranges.Add(new[]{at+36,4});}
            foreach(var range in ranges)for(int i=0;i<range[1];i++)if(headers[range[0]+i]!=file[range[0]+i])throw new InvalidOperationException("Loaded section/header contract mismatch");
            byte[] snapshot=(byte[])file.Clone();
            foreach(var section in layout.sections){
                if((section.Flags&0x20000000)==0 || section.RawSize==0)continue;
                Array.Clear(snapshot,(int)section.Raw,(int)section.RawSize);
                for(uint offset=0;offset<section.RawSize;offset+=0x1000){
                    int count=(int)Math.Min(0x1000u,section.RawSize-offset);
                    if((ulong)section.Rva+offset+(uint)count>moduleSize)continue;
                    byte[] page=read(checked(loadBase+section.Rva+offset),count);
                    // Unreadable/discarded code stays zero. Never fall back to stale disk bytes.
                    if(page!=null && page.Length==count)Array.Copy(page,0,snapshot,section.Raw+offset,count);
                }
            }
            Array.Copy(BitConverter.GetBytes(loadBase),0,snapshot,pe+24+28,4);
            // Captured instructions already contain loader relocations.
            Array.Clear(snapshot,pe+24+96+5*8,8);
            return new ExecutableStructure(snapshot);
        }
        public byte[] ExpectedLive(uint rva,int size,uint loadBase){
            var b=Code(rva,size);long delta=(long)loadBase-PreferredBase;
            foreach(uint relocation in relocations){if((ulong)relocation+4<=rva || relocation>=(ulong)rva+(uint)size)continue;
                if(relocation<rva || (ulong)relocation+4>(ulong)rva+(uint)size)throw new InvalidOperationException("Partial relocation proof");
                int at=(int)(relocation-rva);uint value=unchecked((uint)(BitConverter.ToUInt32(b,at)+delta));Array.Copy(BitConverter.GetBytes(value),0,b,at,4);}
            return b;
        }
        public void ValidateLive(uint loadBase,uint moduleSize,Func<uint,int,byte[]> read){
            if((moduleSize!=ImageSize && moduleSize!=DeclaredImageSize) || loadBase<0x10000 || (ulong)loadBase+moduleSize>0x100000000UL)throw new InvalidOperationException("Loaded PE range mismatch");
            foreach(var p in proofs){if((ulong)p.Rva+(uint)p.Size>moduleSize)throw new InvalidOperationException("Code proof outside loaded module");ValidateRegion(loadBase,p.Rva,p.Size,read);}
        }
        public void ValidateRegion(uint loadBase,uint rva,int size,Func<uint,int,byte[]> read){
                var expected=ExpectedLive(rva,size,loadBase);var actual=read(checked(loadBase+rva),size);
                if(actual==null || actual.Length!=expected.Length)throw new InvalidOperationException("Cannot read live code RVA 0x"+rva.ToString("X"));
                for(int i=0;i<expected.Length;i++)if(actual[i]!=expected[i])throw new InvalidOperationException("Live code differs at RVA 0x"+(rva+i).ToString("X"));
        }
    }
}

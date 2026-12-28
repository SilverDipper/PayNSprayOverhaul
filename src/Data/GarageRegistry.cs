namespace PayNSprayOverhaul {
    internal sealed class GarageSite {
        public readonly string Id;
        public readonly GTA.Vector3 Anchor;
        public readonly GarageBounds Bounds;
        public readonly bool ServiceCandidate;
        public bool Northwood {get{return Id=="PNS_MH5";}}
        public GarageSite(string id,float minX,float maxX,float minY,float maxY,float floor,float ceiling,bool service) {
            Id=id;Bounds=new GarageBounds(minX,maxX,minY,maxY,floor,ceiling);ServiceCandidate=service;
            Anchor=new GTA.Vector3(Bounds.X,Bounds.Y,floor+1.4f);
            if(Northwood)Anchor=new GTA.Vector3(-307f,1539f,21f); // Preserve the tested parking geometry.
        }
    }
    internal static class GarageRegistry {
        // Installed WPL bounds. Only Northwood has previously verified live service control.
        public static readonly GarageSite[] Sites = {
            new GarageSite("NJ1PnS",-1153.39f,-1142.57f,1182.04f,1195.11f,16.0371f,20.538f,true),
            new GarageSite("Bs3RS",1055.79f,1060.71f,-303.149f,-290.103f,20.3572f,24.2534f,true),
            new GarageSite("NJ3PNS",-1303.33f,-1297.13f,278.24f,288.108f,9.74679f,14.4182f,true),
            new GarageSite("PNS_MH3",-517.649f,-508.588f,361.07f,372.64f,5.39358f,9.85882f,true),
            new GarageSite("PNS_MH5",-311.885f,-302.824f,1533.69f,1545.26f,19.2148f,23.6801f,true)
        };
    }
}

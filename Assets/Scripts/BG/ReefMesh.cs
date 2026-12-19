using System.Collections.Generic;
using UnityEngine;

// Flat shaded models with one vertex palette and one draw per moving part.
sealed class ReefMesh
{
    readonly List<Vector3> v=new List<Vector3>();
    readonly List<Color> col=new List<Color>();
    public void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint)
    {
        v.Add(a);v.Add(b);v.Add(c);
        col.Add(tint);col.Add(tint);col.Add(tint);
    }
    public void Beam(Vector3 a,Vector3 b,float ra,float rb,Color tint,int n=7)
    {
        var axis=(b-a).normalized;
        var u=Vector3.Cross(axis,Mathf.Abs(axis.z)>.8f?Vector3.right:Vector3.forward).normalized;
        var w=Vector3.Cross(axis,u);
        var d=u;
        for(int i=1;i<=n;i++)
        {
            float t=i*(2*Mathf.PI/n);
            Vector3 e=Mathf.Cos(t)*u+Mathf.Sin(t)*w;
            if(ra>0){Tri(a+ra*d,a+ra*e,b+rb*d,tint);Tri(a,a+ra*e,a+ra*d,tint);}
            if(rb>0){Tri(b+rb*d,a+ra*e,b+rb*e,tint);Tri(b,b+rb*d,b+rb*e,tint);}
            d=e;
        }
    }
    public void Oval(Vector3 p,Vector3 size,Color tint,int n=10,int rings=6)
    {
        Vector3 Point(int i,int j)
        {
            float a=i*2*Mathf.PI/n,t=(j/(float)rings-.5f)*Mathf.PI;
            return p+Vector3.Scale(size,new Vector3(Mathf.Cos(t)*Mathf.Cos(a),Mathf.Cos(t)*Mathf.Sin(a),Mathf.Sin(t)));
        }
        for(int j=0;j<rings;j++)for(int i=0;i<n;i++)
        {
            if(j>0)Tri(Point(i,j),Point(i+1,j),Point(i,j+1),tint);
            if(j<rings-1)Tri(Point(i,j+1),Point(i+1,j),Point(i+1,j+1),tint);
        }
    }
    public void Ring(float r,float width,Color tint,int count=40)
    {
        var last=Vector3.right*r;
        for(int i=1;i<=count;i++)
        {
            var p=Quaternion.AngleAxis(360f*i/count,Vector3.forward)*Vector3.right*r;
            Beam(last,p,width,width,tint,5);last=p;
        }
    }
    public Mesh Finish(string label)
    {
        var m=new Mesh{name=label};
        m.SetVertices(v);m.SetColors(col);var indices=new int[v.Count];
        for(int i=0;i<v.Count;i++)indices[i]=i;
        m.SetTriangles(indices,0);m.RecalculateNormals();
        return m;
    }
}
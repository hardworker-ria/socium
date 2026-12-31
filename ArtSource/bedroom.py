"""Cotton quilts fitted over the sleeping pose, Y up. Exported by make.py."""
def quilt(name, shades):
    model(name)
    # From the footboard to the turned-down hem below the shoulders.
    cols, rows = 32, 54
    verts, faces, dyes = [], [], []
    for j in range(rows+1):
        v=j/rows
        for i in range(cols+1):
            u=i/cols*2-1
            hem=v>.89
            z=-.877+1.276*v+.017*sin(6*u+v)*v**5
            edge=abs(u)
            x=.484*u+.005*sin(15*v+2*u)
            drop=max(0,(edge-.72)/.28)
            # Round the knees and chest. Fold over both sides of the mattress.
            core=.977+.042*v+.018*cos(5*v+.4)
            loft=.029*cos(4.5*u-1.6*v)+.023*sin(13*u+2.6*v)*sin(9*v)
            tuck=.026*(.5+.5*cos(31.4*v+.5*sin(u*6)))
            y=core+loft+tuck-.115*edge**3-.44*drop**2
            y-=.187*max(0,1-v*14)**2
            if hem: y+=.033*sin((v-.89)/.11*pi)
            verts.append((x,y,z))
            if i==0 or j==0: continue
            q=len(verts)-1
            faces.append((q-cols-2,q-1,q,q-cols-1))
            border=i in (1,32) or j in (1,48,54)
            stitch=i%8==0 or j%9==0
            dyes.append(3 if border else 2 if hem else 1 if stitch else 0)
    # A thin underside closes the silhouette when the camera is low.
    n=len(verts)
    verts += [(x,y-.025,z) for x,y,z in verts]
    faces += [tuple(k+n for k in reversed(f)) for f in faces]
    dyes += [0]*len(dyes)
    ring=list(range(cols))+[j*(cols+1)+cols for j in range(rows)]
    ring+=list(range(n-1,n-1-cols,-1))+[j*(cols+1) for j in range(rows,0,-1)]
    for a,b in zip(ring,ring[1:]+ring[:1]):
        faces.append((a,a+n,b+n,b))
        dyes.append(3)
    add(verts,faces,shades[0],True)
    palette.extend(shades[1:])
    for f,k in zip(bm.faces,dyes): f.material_index=k

quilt('Quilt0',['556d72','687b7e','a8a99a','394b50'])
quilt('Quilt1',['80564b','926c58','bcaa89','573d34'])

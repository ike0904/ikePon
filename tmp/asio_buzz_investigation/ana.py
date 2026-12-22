import sys, numpy as np, wave, struct
fn=sys.argv[1]
d=open(fn,'rb').read()
# parse RIFF for data chunk
i=12; fmt=None; data=None
while i<len(d)-8:
    cid=d[i:i+4]; sz=struct.unpack('<I',d[i+4:i+8])[0]
    if cid==b'fmt ': fmt=struct.unpack('<HHIIHH',d[i+8:i+24])
    if cid==b'data': data=d[i+8:i+8+sz] if sz else d[i+8:]; data=data[:len(data)//8*8]
    if cid==b'data' and not sz: break
    i+=8+sz+(sz&1)
x=np.frombuffer(data,dtype='<f4').reshape(-1,2)
sr=fmt[2]; print('fmt',fmt,'frames',len(x),'sec',len(x)/sr)
L=x[:,0]
nz=np.nonzero(np.abs(L)>1e-4)[0]
if len(nz)==0: print('all silent'); sys.exit()
print('nonzero from %.3fs to %.3fs, peak %.3f'%(nz[0]/sr,nz[-1]/sr,np.abs(x).max()))
seg=L[nz[0]:nz[-1]]
# repeated 832 blocks
B=832; rep=0; tot=0
for k in range(nz[0]//B+1, nz[-1]//B-1):
    a=L[k*B:(k+1)*B]; b=L[(k+1)*B:(k+2)*B]
    if np.abs(a).max()>1e-3:
        tot+=1
        if np.allclose(a,b): rep+=1
print('832-block repeats',rep,'/',tot)
# boundary jumps vs interior jumps
dif=np.abs(np.diff(L))
idx=np.arange(len(dif))
act=(idx>nz[0])&(idx<nz[-1])
bd=act&((idx+1)%B==0)
print('mean |diff| interior %.5f boundary %.5f ; max boundary %.4f max interior %.4f'%(dif[act&~bd].mean(),dif[bd].mean(),dif[bd].max(),dif[act&~bd].max()))
# spectrum
s=seg[:sr*4] if len(seg)>sr*4 else seg
S=np.abs(np.fft.rfft(s*np.hanning(len(s)))); f=np.fft.rfftfreq(len(s),1/sr)
top=np.argsort(S)[-12:][::-1]; print('top freqs',[round(f[t],1) for t in top])
# energy at 57.7Hz multiples vs neighbors

using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using HarmonyLib;
using static Bone22.Fabric;
namespace Bone22;

// Only used for a library entry supplied as a cropped JPEG and alpha.
// Resolve and decode JPEG pieces on the game's thread using its bounded LRU.
// IAMGRI's managed compositor runs on the fitting thread with its worker
// guard enabled. That guard forbids a Unity JPEG decode on a cache miss.
internal sealed class Fragments {
    readonly Type type=Plugin.TypeOf("PhotoSwap");
    readonly MethodInfo load,compose,fit,jpeg;
    readonly FieldInfo library,guard;
    readonly ConcurrentQueue<Job> work=new();
    sealed record Job(string Head,string Body,byte[] Jpeg,TaskCompletionSource<(object,object)> Ready);
    internal Fragments(){
        var methods=type.GetMethods(BindingFlags.Static|BindingFlags.NonPublic);
        jpeg=methods.Single(x=>x.Name=="Jpeg"&&x.GetParameters().Length==3);
        load=methods.Single(x=>x.Name=="Load"&&x.GetParameters().Length==2);
        compose=methods.Single(x=>x.Name=="Compose"&&x.GetParameters().Length==6);
        fit=methods.Single(x=>x.Name=="Fit"&&x.GetParameters().Length==7);
        library=AccessTools.Field(type,"_photos");
        guard=AccessTools.Field(type,"_onWorker");
        if(guard?.IsDefined(typeof(ThreadStaticAttribute),false)!=true)throw new InvalidOperationException("JPEG worker guard unavailable");
    }
    internal void Pump(){
        if(!work.TryDequeue(out var req)||req.Ready.Task.IsCompleted)return;
        try{
            var dict=(IDictionary)library.GetValue(null);
            var head=dict?[req.Head];var body=dict?[req.Body];
            if(head==null||body==null)throw new InvalidDataException("Missing identity "+req.Head+" / "+req.Body);
            if(req.Jpeg!=null){
                // The calibrated coordinates belong to the exact JPEG, not
                // to any replacement with the same id in the portrait cache.
                var args=new object[]{req.Jpeg,0,0};
                var rgba=(byte[])jpeg.Invoke(null,args);
                req.Ready.TrySetResult((new Image(rgba,(int)args[1],(int)args[2]),Cached("bodies",req.Body)));
                return;
            }
            load.Invoke(null,new object[]{"heads",req.Head});
            load.Invoke(null,new object[]{"bodies",req.Body});
            req.Ready.TrySetResult((head,body));
        }catch(Exception e){req.Ready.TrySetException(e.GetBaseException());}
    }
    Image Cached(string folder,string key){
        var pic=load.Invoke(null,new object[]{folder,key});
        object Field(string member)=>AccessTools.Field(pic.GetType(),member).GetValue(pic);
        return new((byte[])Field("Px"),(int)Field("W"),(int)Field("H"));
    }
    internal (Image,Image) Make(string head,string body,float sizing,Image mask,StoredCrops.Layout crop,byte[] jpegBytes,Image alpha){
        guard.SetValue(null,true);
        for(int attempt=0;;attempt++){
            var done=new TaskCompletionSource<(object,object)>(TaskCreationOptions.RunContinuationsAsynchronously);
            work.Enqueue(new(head,body,jpegBytes,done));
            var (p,d)=done.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
            try{
                if(crop!=null){
                    var photo=(Image)p;
                    if(alpha!=null){
                        if(photo.W!=alpha.W||photo.H!=alpha.H)throw new InvalidDataException("Incorrect crop alpha size");
                        for(int i=0;i<photo.P.Length;i+=4)photo.P[i+3]=alpha.P[i];
                    }
                    return (StoredCrops.Place(photo,(Image)d,mask,crop),mask);
                }
                var args=new object[]{p,d,sizing,0,0,0d};
                var data=(byte[])compose.Invoke(null,args);
                int w=(int)args[3],h=(int)args[4];
                if(w!=mask.W||h!=mask.H||data.Length!=4*w*h)throw new InvalidDataException("Donor size changed");
                var offsets=new object[]{p,d,sizing,0d,0d,0d,0};
                fit.Invoke(null,offsets);
                int delta=(int)offsets[6];
                if(delta>0){
                    var shifted=new byte[data.Length];
                    Buffer.BlockCopy(mask.P,0,shifted,delta*w*4,(h-delta)*w*4);
                    mask=new(shifted,w,h);
                }
                return (new(data,w,h),mask);
            }catch(TargetInvocationException ex) when(attempt==0&&ex.InnerException is InvalidOperationException){
                // Game's own portrait queue may have evicted a piece. Re-warm once.
            }
        }
    }
}
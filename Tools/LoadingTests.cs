using System;
using System.Collections;
using VisionStarchasers;

static class LoadingTests
{
    static int count;
    static void Check(bool ok,string message){count++;if(!ok)throw new Exception("FAILED: "+message);}
    static IEnumerator Steps(int failAt,Action cleanup)
    {
        try
        {
            if(failAt==0)throw new InvalidOperationException("chart");
            yield return "audio";
            if(failAt==1)throw new NullReferenceException("background");
            yield return "ready";
            if(failAt==2)throw new TimeoutException("audio timeout");
        }
        finally{cleanup();}
    }
    static void Main()
    {
        for(int fail=0;fail<3;fail++)
        {
            string state="Loading";int cleanups=0,errors=0,yields=0;
            Exception captured=null;
            var guarded=new GuardedEnumerator(Steps(fail,()=>cleanups++),()=>true,e=>{captured=e;errors++;state="Error";});
            while(guarded.MoveNext())yields++;
            Check(state=="Error" && captured!=null,"failure before/after a yield always leaves Loading");
            Check(yields==fail && cleanups==1 && errors==1,"faulted asynchronous load reports once and disposes its request scope");
            Check(!guarded.MoveNext() && errors==1,"faulted coroutine cannot run or report again");
            guarded.Dispose();Check(cleanups==1,"repeat disposal cannot replay cleanup");
        }
        int disposed=0,failures=0,ticket=1;
        var old=new GuardedEnumerator(Steps(-1,()=>disposed++),()=>ticket==1,e=>failures++);
        Check(old.MoveNext() && (string)old.Current=="audio","pending load exposes its yield normally");
        ticket=2;
        Check(!old.MoveNext() && disposed==1 && failures==0,"cancelled or superseded load cleans up without replacing the new screen with an error");
        int finished=0;
        var success=new GuardedEnumerator(Steps(-1,()=>finished++),()=>true,e=>failures++);
        Check(success.MoveNext() && success.MoveNext() && !success.MoveNext() && finished==1 && failures==0,"successful load finishes and disposes once");
        var cleanupFault=new GuardedEnumerator(new BadDispose(),()=>true,e=>failures++);
        Check(!cleanupFault.MoveNext() && failures==1,"cleanup failure also exits the loading state through its error callback");
        Console.WriteLine("PASS: "+count+" asynchronous loading failure, cancellation and cleanup assertions.");
    }
    sealed class BadDispose:IEnumerator,IDisposable
    {public object Current=>null;public bool MoveNext()=>false;public void Reset(){}public void Dispose()=>throw new Exception("dispose");}
}

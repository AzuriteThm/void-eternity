using System;
using System.Collections;

namespace VisionStarchasers
{
    // Unity stops an iterator on an uncaught exception without changing the
    // application's loading state. Catch failures across every yielded frame.
    public sealed class GuardedEnumerator : IEnumerator, IDisposable
    {
        readonly IEnumerator operation;
        readonly Func<bool> isCurrent;
        readonly Action<Exception> failed;
        bool finished;
        public object Current {get;private set;}
        public GuardedEnumerator(IEnumerator operation,Func<bool> isCurrent,Action<Exception> failed)
        {this.operation=operation;this.isCurrent=isCurrent;this.failed=failed;}
        public bool MoveNext()
        {
            if(finished)return false;
            try
            {
                if(!isCurrent()){Dispose();return false;}
                if(operation.MoveNext()){Current=operation.Current;return true;}
                Dispose();return false;
            }
            catch(Exception error)
            {
                try{Dispose();}catch(Exception disposeError){error=new AggregateException(error,disposeError);}
                failed(error);return false;
            }
        }
        public void Dispose()
        {
            if(finished)return;
            finished=true;Current=null;
            (operation as IDisposable)?.Dispose();
        }
        public void Reset()=>throw new NotSupportedException();
    }
}

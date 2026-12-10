namespace AcrossTheEdge.Callback
{
    public delegate void Callback();
    public delegate TReturn Callback<TReturn>();
    public delegate TReturn Callback<TReturn, TValue>(TValue param);
    public delegate TReturn Callback<TReturn, TValue1, TValue2>(TValue1 param1, TValue2 param2);
    public delegate TReturn Callback<TReturn, TValue1, TValue2, TValue3>(TValue1 param1, TValue2 param2, TValue3 param3);
}

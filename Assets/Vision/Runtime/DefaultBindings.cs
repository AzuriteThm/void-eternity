namespace VisionStarchasers
{
    public static class DefaultBindings
    {
        public const int ProfileVersion=7;
        public static string[] CreateKeys() => new[]{"E","F","J","I"};
        public static string[] UpgradeKeys(string[] keys,int sourceVersion)
        {
            if(keys==null || keys.Length!=4 || (sourceVersion<2
                && keys[0]=="D" && keys[1]=="F" && keys[2]=="J" && keys[3]=="K"))
                return CreateKeys();
            return (string[])keys.Clone();
        }
    }
}

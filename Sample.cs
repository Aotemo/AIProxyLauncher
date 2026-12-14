class Sample {static void Main(string[] args){System.IO.File.WriteAllText("result.txt",System.Environment.GetEnvironmentVariable("HTTP_PROXY")+" "+string.Join(" ",args));}}

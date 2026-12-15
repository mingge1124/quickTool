class Probe {
    static void Main() {
        System.IO.File.WriteAllText(typeof(Probe).Assembly.Location+".ok", "ok");
    }
}

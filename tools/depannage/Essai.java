import com.phoenixutima.vrfps.patch.Patch; import java.io.File;
/** Au PC : Essai <ancienne.apk> <adresse de la nouvelle.apk> <sortie> */
public class Essai { public static void main(String[] a) throws Exception {
  Patch p = new Patch(); long t = System.currentTimeMillis(); final String[] last = { "" };
  p.run(new File(a[0]), Patch.get(a[1] + ".blocs", 0, -1), a[1], new File(a[2]), new Patch.Say() { public void step(String s, int n) { if (!s.equals(last[0])) System.out.println(last[0] = s); } });
  System.out.println((p.fetched >> 20) + " Mo pris, " + (System.currentTimeMillis() - t) / 1000 + " s"); } }

package com.phoenixutima.vrfps.patch;

import java.io.*;
import java.net.*;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicLong;
import java.util.zip.GZIPInputStream;

/** Refait la nouvelle appli à partir de celle qui est installée et des seuls morceaux qui manquent. Même découpage que Core/UpdateBlocks.cs. Sans Android : s'essaie au PC. */
public final class Patch {
    public interface Say { void step(String what, int percent); }

    static final int SMALLEST = 8 << 10, LARGEST = 128 << 10, BITS = 15, WINDOW = 32, GAP = 32 << 10, MOST = 4 << 20;
    static final int[] GEAR = new int[256];
    static {
        int x = (int) 2463534242L;
        for (int i = 0; i < 256; i++) { x ^= x << 13; x ^= x >>> 17; x ^= x << 5; GEAR[i] = x; }
    }

    static final class Block { ByteBuffer key; int length; long at; }

    long size;
    byte[] sha;
    final List<Block> blocks = new ArrayList<>();
    /** Octets téléchargés. */
    public long fetched;

    static int next(byte[] b, int from, int end) {
        int stop = Math.min(end, from + LARGEST), i = from + SMALLEST;
        if (i >= stop) return stop;
        int h = 0;
        for (int k = i - WINDOW; k < i; k++) h = (h << 1) + GEAR[b[k] & 255];
        for (; i < stop; i++) { h = (h << 1) + GEAR[b[i] & 255]; if (h >>> (32 - BITS) == 0) return i + 1; }
        return stop;
    }

    static ByteBuffer key(MessageDigest d, byte[] b, int from, int n) { d.reset(); d.update(b, from, n); return ByteBuffer.wrap(Arrays.copyOf(d.digest(), 16)); }

    void read(byte[] packed) throws IOException {
        ByteArrayOutputStream all = new ByteArrayOutputStream();
        try (InputStream z = new GZIPInputStream(new ByteArrayInputStream(packed))) { copy(z, all); }
        ByteBuffer r = ByteBuffer.wrap(all.toByteArray()).order(java.nio.ByteOrder.LITTLE_ENDIAN);
        try {
            if (r.getInt() != 0x314D4256 || r.getInt() != 1) throw new IOException("sommaire inconnu");
            byte[] name = new byte[r.getShort()]; r.get(name);
            if (!new String(name, StandardCharsets.UTF_8).equals("jeu.apk")) throw new IOException("sommaire inconnu");
            size = r.getLong(); sha = new byte[32]; r.get(sha);
            if (r.get() != 0) throw new IOException("sommaire inconnu");
            long at = 0;
            for (int n = r.getInt(); n > 0; n--) {
                Block b = new Block(); byte[] k = new byte[16]; r.get(k); b.key = ByteBuffer.wrap(k);
                b.length = r.getInt(); b.at = r.getLong(); int stored = r.getInt();
                // Les blocs de l'appli se suivent, tels quels : leur place dans le fichier publié est leur place dans l'appli.
                if (b.at != at || stored != b.length || b.length <= 0 || b.length > LARGEST) throw new IOException("sommaire abîmé");
                at += b.length; blocks.add(b);
            }
            if (at != size) throw new IOException("sommaire abîmé");
        } catch (java.nio.BufferUnderflowException | NegativeArraySizeException e) { throw new IOException("sommaire abîmé"); }
    }

    /** installed peut être null : tout se télécharge alors. */
    public void run(File installed, byte[] manifest, final String url, final File to, final Say say) throws Exception {
        read(manifest);
        if (to.length() == size && Arrays.equals(print(to), sha)) return; // déjà prête
        final Map<ByteBuffer, Long> have = new HashMap<>();
        MessageDigest d = MessageDigest.getInstance("SHA-256");
        if (installed != null) try (InputStream in = new FileInputStream(installed)) {
            byte[] b = new byte[4 << 20]; int got = 0; long at = 0, whole = Math.max(1, installed.length());
            for (boolean last = false; !last || got > 0; ) {
                while (!last && got < b.length) { int n = in.read(b, got, b.length - got); if (n <= 0) last = true; else got += n; }
                int from = 0;
                while (got - from >= LARGEST || (last && from < got)) { int end = next(b, from, got); have.put(key(d, b, from, end - from), at + from); from = end; }
                System.arraycopy(b, from, b, 0, got - from); got -= from; at += from;
                say.step("Comparaison avec le jeu installé", (int) (at * 100 / whole));
            }
        }
        final List<List<Block>> asks = new ArrayList<>(); long all = 0;
        try (RandomAccessFile out = new RandomAccessFile(to, "rw"); RandomAccessFile old = installed == null ? null : new RandomAccessFile(installed, "r")) {
            out.setLength(size);
            byte[] b = new byte[LARGEST]; List<Block> ask = null; long end = 0;
            for (Block k : blocks) {
                Long mine = have.get(k.key);
                if (mine != null) { old.seek(mine); old.readFully(b, 0, k.length); out.seek(k.at); out.write(b, 0, k.length); continue; }
                if (ask == null || k.at - end > GAP || k.at + k.length - ask.get(0).at > MOST) { ask = new ArrayList<>(); asks.add(ask); }
                ask.add(k); end = k.at + k.length;
            }
        }
        for (List<Block> a : asks) { Block z = a.get(a.size() - 1); all += z.at + z.length - a.get(0).at; }
        final long total = Math.max(1, all); fetched = all;
        final AtomicLong done = new AtomicLong();
        ExecutorService four = Executors.newFixedThreadPool(4);
        try {
            List<Future<?>> jobs = new ArrayList<>();
            for (final List<Block> a : asks) jobs.add(four.submit(new Callable<Void>() { public Void call() throws Exception {
                long from = a.get(0).at, end = a.get(a.size() - 1).at + a.get(a.size() - 1).length;
                for (int tries = 1; ; tries++) {
                    try {
                        byte[] data = get(url, from, end);
                        MessageDigest m = MessageDigest.getInstance("SHA-256");
                        try (RandomAccessFile out = new RandomAccessFile(to, "rw")) {
                            for (Block k : a) {
                                int o = (int) (k.at - from);
                                if (!key(m, data, o, k.length).equals(k.key)) throw new IOException("morceau abîmé");
                                out.seek(k.at); out.write(data, o, k.length);
                            }
                        }
                        break;
                    } catch (IOException e) { if (tries >= 5) throw e; Thread.sleep(800L * tries); }
                }
                long now = done.addAndGet(end - from);
                say.step("Téléchargement de " + (total >> 20) + " Mo", (int) (now * 100 / total));
                return null;
            } }));
            for (Future<?> j : jobs) j.get();
        } catch (ExecutionException e) { throw e.getCause() instanceof Exception ? (Exception) e.getCause() : e; }
        finally { four.shutdownNow(); }
        say.step("Vérification", 100);
        if (!Arrays.equals(print(to), sha)) { to.delete(); throw new IOException("le fichier refait n'est pas le bon"); }
    }

    static byte[] print(File f) throws Exception {
        MessageDigest d = MessageDigest.getInstance("SHA-256"); byte[] b = new byte[1 << 17];
        try (InputStream in = new FileInputStream(f)) { for (int n; (n = in.read(b)) > 0; ) d.update(b, 0, n); }
        return d.digest();
    }

    static void copy(InputStream in, OutputStream out) throws IOException { byte[] b = new byte[1 << 16]; for (int n; (n = in.read(b)) > 0; ) out.write(b, 0, n); }

    /** to < 0 : tout. */
    public static byte[] get(String url, long from, long to) throws IOException {
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        c.setConnectTimeout(15000); c.setReadTimeout(30000);
        c.setRequestProperty("User-Agent", "game-updater/1.0");
        c.setRequestProperty("Accept-Encoding", "identity");
        if (to >= 0) c.setRequestProperty("Range", "bytes=" + from + "-" + (to - 1));
        try {
            int code = c.getResponseCode();
            if (code != (to >= 0 ? 206 : 200)) throw new IOException("réponse " + code);
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            try (InputStream in = c.getInputStream()) { copy(in, out); }
            if (to >= 0 && out.size() != to - from) throw new IOException("morceau incomplet");
            return out.toByteArray();
        } finally { c.disconnect(); }
    }
}

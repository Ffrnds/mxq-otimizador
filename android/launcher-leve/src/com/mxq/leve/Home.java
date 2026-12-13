package com.mxq.leve;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.BroadcastReceiver;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Bundle;
import android.provider.Settings;
import android.text.TextUtils;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.AdapterView;
import android.widget.BaseAdapter;
import android.widget.GridView;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextClock;
import android.widget.TextView;
import android.widget.Toast;

import java.text.Collator;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.Comparator;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

/**
 * Launcher minimo para TV box: uma grade com os apps instalados,
 * navegavel pelo controle remoto. Sem servicos, sem internet, sem anuncios.
 *
 * OK = abre o app.  Segurar OK = abre "Informacoes do app" (limpar cache, desinstalar).
 */
public class Home extends Activity {

    /** Apps que nunca aparecem na grade (o proprio launcher e os launchers antigos). */
    private static final Set<String> HIDDEN = new HashSet<String>(Arrays.asList(
            "com.mxq.leve",
            "com.droidlogic.mboxlauncher",
            "com.rk_itvui.allapp"));

    /** Apps fixados no inicio da grade, nesta ordem. */
    private static final List<String> PINNED = Arrays.asList(
            "com.unitvnet.tvod");

    private static final int BG = Color.rgb(16, 20, 24);
    private static final int ACCENT = Color.rgb(45, 108, 223);

    private final List<App> apps = new ArrayList<App>();
    private AppAdapter adapter;
    private GridView grid;
    private BroadcastReceiver packageReceiver;

    private static final class App {
        ComponentName component;
        CharSequence label;
        Drawable icon;
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);

        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BG);
        root.setPadding(dp(48), dp(32), dp(48), dp(24));

        TextClock clock = new TextClock(this);
        clock.setFormat24Hour("HH:mm");
        clock.setFormat12Hour("HH:mm");
        clock.setTextColor(Color.WHITE);
        clock.setTextSize(TypedValue.COMPLEX_UNIT_SP, 40);
        clock.setTypeface(Typeface.create("sans-serif-light", Typeface.NORMAL));
        root.addView(clock);

        TextClock date = new TextClock(this);
        date.setFormat24Hour("EEEE, d 'de' MMMM");
        date.setFormat12Hour("EEEE, d 'de' MMMM");
        date.setTextColor(Color.rgb(160, 170, 180));
        date.setTextSize(TypedValue.COMPLEX_UNIT_SP, 16);
        LinearLayout.LayoutParams dateLp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        dateLp.bottomMargin = dp(24);
        root.addView(date, dateLp);

        grid = new GridView(this);
        grid.setNumColumns(GridView.AUTO_FIT);
        grid.setColumnWidth(dp(150));
        grid.setStretchMode(GridView.STRETCH_SPACING_UNIFORM);
        grid.setVerticalSpacing(dp(16));
        grid.setHorizontalSpacing(dp(16));
        grid.setSelector(rounded(ACCENT));
        grid.setDrawSelectorOnTop(false);
        grid.setCacheColorHint(Color.TRANSPARENT);
        grid.setVerticalScrollBarEnabled(false);
        grid.setFocusable(true);
        root.addView(grid, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f));

        adapter = new AppAdapter();
        grid.setAdapter(adapter);

        grid.setOnItemClickListener(new AdapterView.OnItemClickListener() {
            @Override
            public void onItemClick(AdapterView<?> parent, View view, int position, long id) {
                launch(apps.get(position));
            }
        });
        grid.setOnItemLongClickListener(new AdapterView.OnItemLongClickListener() {
            @Override
            public boolean onItemLongClick(AdapterView<?> parent, View view, int position, long id) {
                openAppInfo(apps.get(position));
                return true;
            }
        });

        setContentView(root);

        packageReceiver = new BroadcastReceiver() {
            @Override
            public void onReceive(Context context, Intent intent) {
                loadApps();
            }
        };
        IntentFilter filter = new IntentFilter();
        filter.addAction(Intent.ACTION_PACKAGE_ADDED);
        filter.addAction(Intent.ACTION_PACKAGE_REMOVED);
        filter.addAction(Intent.ACTION_PACKAGE_CHANGED);
        filter.addDataScheme("package");
        registerReceiver(packageReceiver, filter);

        loadApps();
    }

    @Override
    protected void onResume() {
        super.onResume();
        loadApps();
        grid.requestFocus();
    }

    @Override
    protected void onDestroy() {
        if (packageReceiver != null) {
            unregisterReceiver(packageReceiver);
        }
        super.onDestroy();
    }

    @Override
    public void onBackPressed() {
        // Tela inicial: o botao voltar nao faz nada aqui.
    }

    private void loadApps() {
        PackageManager pm = getPackageManager();
        Map<String, App> byPackage = new HashMap<String, App>();

        // Apps de TV (leanback) tem prioridade; depois os apps comuns.
        collect(pm, "android.intent.category.LEANBACK_LAUNCHER", byPackage);
        collect(pm, Intent.CATEGORY_LAUNCHER, byPackage);

        List<App> pinned = new ArrayList<App>();
        for (String pkg : PINNED) {
            App a = byPackage.remove(pkg);
            if (a != null) pinned.add(a);
        }

        List<App> rest = new ArrayList<App>(byPackage.values());
        final Collator collator = Collator.getInstance();
        Collections.sort(rest, new Comparator<App>() {
            @Override
            public int compare(App x, App y) {
                return collator.compare(x.label.toString(), y.label.toString());
            }
        });

        apps.clear();
        apps.addAll(pinned);
        apps.addAll(rest);
        adapter.notifyDataSetChanged();
    }

    private static void collect(PackageManager pm, String category, Map<String, App> out) {
        Intent query = new Intent(Intent.ACTION_MAIN);
        query.addCategory(category);
        List<ResolveInfo> found = pm.queryIntentActivities(query, 0);
        for (ResolveInfo ri : found) {
            String pkg = ri.activityInfo.packageName;
            if (HIDDEN.contains(pkg) || out.containsKey(pkg)) continue;
            App a = new App();
            a.component = new ComponentName(pkg, ri.activityInfo.name);
            a.label = ri.loadLabel(pm);
            if (a.label == null) a.label = pkg;
            a.icon = ri.loadIcon(pm);
            out.put(pkg, a);
        }
    }

    private void launch(App app) {
        Intent i = new Intent(Intent.ACTION_MAIN);
        i.setComponent(app.component);
        i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED);
        try {
            startActivity(i);
        } catch (ActivityNotFoundException | SecurityException e) {
            Toast.makeText(this, "Não foi possível abrir " + app.label, Toast.LENGTH_SHORT).show();
        }
    }

    private void openAppInfo(App app) {
        Intent i = new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                Uri.fromParts("package", app.component.getPackageName(), null));
        i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        try {
            startActivity(i);
        } catch (ActivityNotFoundException e) {
            Toast.makeText(this, "Informações do app indisponíveis", Toast.LENGTH_SHORT).show();
        }
    }

    private final class AppAdapter extends BaseAdapter {
        @Override public int getCount() { return apps.size(); }
        @Override public Object getItem(int position) { return apps.get(position); }
        @Override public long getItemId(int position) { return position; }

        @Override
        public View getView(int position, View convertView, ViewGroup parent) {
            LinearLayout cell;
            ImageView icon;
            TextView label;
            if (convertView == null) {
                cell = new LinearLayout(Home.this);
                cell.setOrientation(LinearLayout.VERTICAL);
                cell.setGravity(Gravity.CENTER_HORIZONTAL);
                cell.setPadding(dp(8), dp(14), dp(8), dp(12));

                icon = new ImageView(Home.this);
                icon.setScaleType(ImageView.ScaleType.FIT_CENTER);
                cell.addView(icon, new LinearLayout.LayoutParams(dp(72), dp(72)));

                label = new TextView(Home.this);
                label.setTextColor(Color.WHITE);
                label.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15);
                label.setGravity(Gravity.CENTER_HORIZONTAL);
                label.setSingleLine(true);
                label.setEllipsize(TextUtils.TruncateAt.END);
                LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
                lp.topMargin = dp(10);
                cell.addView(label, lp);
            } else {
                cell = (LinearLayout) convertView;
                icon = (ImageView) cell.getChildAt(0);
                label = (TextView) cell.getChildAt(1);
            }
            App app = apps.get(position);
            icon.setImageDrawable(app.icon);
            label.setText(app.label);
            return cell;
        }
    }

    private GradientDrawable rounded(int color) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(14));
        return d;
    }

    private int dp(int v) {
        return Math.round(TypedValue.applyDimension(
                TypedValue.COMPLEX_UNIT_DIP, v, getResources().getDisplayMetrics()));
    }
}

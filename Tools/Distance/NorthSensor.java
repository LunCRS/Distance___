package com.distance.listening;

import android.app.Activity;
import android.content.Context;
import android.hardware.*;
import android.location.*;
import android.os.*;
import android.view.Surface;
import java.util.List;

/** Sensor callbacks on the UI looper. Coordinates stay in memory on this device. */
public final class NorthSensor implements SensorEventListener, LocationListener {
    private final Activity activity;
    private final SensorManager sensors;
    private final LocationManager locations;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final float[] r = new float[9];
    private final Runnable timeout = () -> finishFix(-2);
    private final float[] state = new float[8];
    private long stamp, fixTime;
    private boolean started;
    private int displayRotation;
    private final double[] position=new double[6]; // status, latitude, longitude, accuracy, age s, GPS provider
    private long positionStamp;
    private Location best;
    private boolean preciseRequested;
    private final LocationListener positionListener=new LocationListener() {
        @Override public void onLocationChanged(Location p) { consider(p); }
        @Override public void onProviderDisabled(String p){}
        @Override public void onProviderEnabled(String p){}
        @Override public void onStatusChanged(String p,int s,Bundle b){}
    };
    private final Runnable endPosition=()->completePosition(best==null?-2:2);

    private synchronized void completePosition(int status) {
        main.removeCallbacks(endPosition);
        try {if(locations!=null)locations.removeUpdates(positionListener);} catch(RuntimeException ignored){}
        if(status==2 && best!=null) {
            position[1]=best.getLatitude();position[2]=best.getLongitude();
            position[3]=best.getAccuracy();positionStamp=best.getElapsedRealtimeNanos();
            position[5]="gps".equals(best.getProvider())?1:0;
            use(best);
        }
        position[0]=status;
        best=null;
    }
    private synchronized void consider(Location p) {
        if(position[0]!=1 || p==null || !p.hasAccuracy() || !(p.getAccuracy()>0 && p.getAccuracy()<=10000)
            || !(Math.abs(p.getLatitude())<=90 && Math.abs(p.getLongitude())<=180))return;
        long age=SystemClock.elapsedRealtimeNanos()-p.getElapsedRealtimeNanos();
        if(age<0 || age>120000000000L)return;
        if(best==null || p.getAccuracy()<best.getAccuracy())best=p;
        if((p.getAccuracy()<=50 || !preciseRequested) && age<30000000000L)completePosition(2);
    }
    public synchronized double[] readPosition() {
        position[4]=(SystemClock.elapsedRealtimeNanos()-positionStamp)*1e-9;
        if(position[0]==2 && position[4]>900)position[0]=-4;
        return position.clone();
    }
    public void cancelPosition() {main.post(()->completePosition(0));}
    public void locate(boolean precise) {
        main.post(()->{
            completePosition(1);
            preciseRequested=precise;
            try {
                if(locations==null){completePosition(-1);return;}
                boolean live=false;
                for(String name:locations.getProviders(true)) {
                    if(!("network".equals(name)||"fused".equals(name)||(precise && "gps".equals(name))))continue;
                    try {
                        // Always request a fresh fix. A recent cache is a fallback for the timeout.
                        locations.requestLocationUpdates(name,500L,0f,positionListener,Looper.getMainLooper());
                        live=true;
                        Location last=locations.getLastKnownLocation(name);
                        if(last!=null) {
                            consider(last);
                            if(position[0]==2)return;
                        }
                    }catch(IllegalArgumentException | SecurityException ignored){}
                }
                if(!live){completePosition(-1);return;}
                main.postDelayed(endPosition,precise?25000:10000);
            }catch(RuntimeException ex){completePosition(-3);}
        });
    }
    public NorthSensor(Activity a) {
        activity=a;
        sensors=(SensorManager)a.getSystemService(Context.SENSOR_SERVICE);
        locations=(LocationManager)a.getSystemService(Context.LOCATION_SERVICE);
    }
    public void start() {
        main.post(() -> {
            if(started) return;
            started=true;
            displayRotation=activity.getWindowManager().getDefaultDisplay().getRotation();
            Sensor sensor=sensors.getDefaultSensor(Sensor.TYPE_ROTATION_VECTOR);
            synchronized(this) {
                state[1]=0;
                stamp=0;
                if(sensor==null || !sensors.registerListener(this,sensor,10000,0,main)) state[1]=-1;
            }
        });
    }
    public void stop() {
        main.post(() -> {
            started=false;
            sensors.unregisterListener(this);
            finishFix(0);
        });
    }
    @Override public synchronized void onSensorChanged(SensorEvent e) {
        if(!started) return;
        SensorManager.getRotationMatrixFromVector(r,e.values);
        // Display up in the device's natural coordinate system. East and magnetic north.
        int axis=(displayRotation==Surface.ROTATION_90 || displayRotation==Surface.ROTATION_270)?0:1;
        float sign=(displayRotation==Surface.ROTATION_90 || displayRotation==Surface.ROTATION_180)?-1f:1f;
        float east=r[axis]*sign, north=r[3+axis]*sign;
        state[2]=e.values.length>=5 && e.values[4]>=0?(float)Math.toDegrees(e.values[4]):-1;
        state[3]=e.accuracy;
        stamp=e.timestamp;
        if(east*east+north*north<.16f){state[1]=-2; return;}
        if(e.accuracy==SensorManager.SENSOR_STATUS_UNRELIABLE || state[2]>35){state[1]=-3; return;}
        state[0]=(float)Math.toDegrees(Math.atan2(east,north));
        state[1]=1;
    }
    @Override public void onAccuracyChanged(Sensor sensor,int accuracy) {}
    public synchronized float[] read() {
        long now=SystemClock.elapsedRealtimeNanos();
        state[4]=stamp==0?-1:(now-stamp)*1e-6f;
        if(state[6]==2 && now-fixTime>21600000000000L)state[6]=-4;
        return state.clone();
    }
    private synchronized boolean use(Location p){
        if(p==null || !p.hasAccuracy() || p.getAccuracy()>50000f) return false;
        long age=SystemClock.elapsedRealtimeNanos()-p.getElapsedRealtimeNanos();
        if(age<0 || age>21600000000000L) return false;
        GeomagneticField field=new GeomagneticField((float)p.getLatitude(),(float)p.getLongitude(),
            p.hasAltitude()?(float)p.getAltitude():0f,System.currentTimeMillis());
        state[5]=field.getDeclination();
        state[7]=p.getAccuracy();
        fixTime=p.getElapsedRealtimeNanos();
        finishFix(2);
        return true;
    }
    private synchronized void finishFix(int result) {
        main.removeCallbacks(timeout);
        try { if(locations!=null) locations.removeUpdates(this); } catch (RuntimeException ignored) {}
        if(result!=0 || state[6]==1) state[6]=result;
    }
    public void requestNorth() {
        main.post(() -> {
            finishFix(1);
            try {
                if(locations==null) {finishFix(-1);return;}
                List<String> active=locations.getProviders(true);
                Location latest=null;
                for(String name:active){
                    if(!"network".equals(name) && !"fused".equals(name) && !"passive".equals(name)) continue;
                    try{
                        Location p=locations.getLastKnownLocation(name);
                        if(p!=null && (latest==null || latest.getElapsedRealtimeNanos()<p.getElapsedRealtimeNanos())) latest=p;
                    }catch(SecurityException ignored){}
                }
                if(use(latest))return;
                boolean requested=false;
                for(String name:active) {
                    if(!"network".equals(name) && !"fused".equals(name)) continue;
                    try {
                        locations.requestLocationUpdates(name,1000L,0f,this,Looper.getMainLooper());
                        requested=true;
                    }catch(IllegalArgumentException | SecurityException ignored){}
                }
                if(!requested){finishFix(-1);return;}
                main.postDelayed(timeout,20000);
            }catch(RuntimeException error){finishFix(-3);}
        });
    }
    @Override public void onLocationChanged(Location p){if(started && state[6]==1)use(p);}
    @Override public void onProviderDisabled(String p){}
    @Override public void onProviderEnabled(String p){}
    @Override public void onStatusChanged(String p,int status,Bundle extras){}
}

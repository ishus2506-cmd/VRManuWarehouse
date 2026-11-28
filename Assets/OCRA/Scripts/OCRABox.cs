using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 5f;
    public bool held;

    Transform[] cartonFlaps;
    Vector3[] closedFlapPositions;
    Quaternion[] closedFlapRotations;
    GameObject tapeStrip;
    bool flapsClosed;
    Coroutine flapAnimation;

    void Awake()
    {
        var rb=GetComponent<Rigidbody>();
        rb.mass=massKg;
        rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
    }

    public void ConfigureCartonFlaps(Transform[] flaps,Vector3[] closedPositions,
        Quaternion[] closedRotations,GameObject tape)
    {
        cartonFlaps=flaps;
        closedFlapPositions=closedPositions;
        closedFlapRotations=closedRotations;
        tapeStrip=tape;
        flapsClosed=false;
        if(tapeStrip!=null) tapeStrip.SetActive(false);
    }

    /// <summary>Animate the open carton flaps into a closed case and expose the tape strip.</summary>
    public void CloseCartonFlaps(float duration=.35f)
    {
        if(flapsClosed || cartonFlaps==null || closedFlapPositions==null ||
            closedFlapRotations==null || cartonFlaps.Length!=closedFlapPositions.Length ||
            cartonFlaps.Length!=closedFlapRotations.Length)
            return;

        if(flapAnimation!=null) StopCoroutine(flapAnimation);
        flapAnimation=StartCoroutine(AnimateFlaps(Mathf.Max(.05f,duration)));
    }

    IEnumerator AnimateFlaps(float duration)
    {
        Vector3[] startPositions=new Vector3[cartonFlaps.Length];
        Quaternion[] startRotations=new Quaternion[cartonFlaps.Length];
        for(int i=0;i<cartonFlaps.Length;i++)
        {
            if(cartonFlaps[i]==null) continue;
            startPositions[i]=cartonFlaps[i].localPosition;
            startRotations[i]=cartonFlaps[i].localRotation;
        }

        float elapsed=0f;
        while(elapsed<duration)
        {
            elapsed+=Time.deltaTime;
            float t=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(elapsed/duration));
            for(int i=0;i<cartonFlaps.Length;i++)
            {
                Transform flap=cartonFlaps[i];
                if(flap==null) continue;
                flap.localPosition=Vector3.Lerp(startPositions[i],closedFlapPositions[i],t);
                flap.localRotation=Quaternion.Slerp(startRotations[i],closedFlapRotations[i],t);
            }
            yield return null;
        }

        for(int i=0;i<cartonFlaps.Length;i++)
        {
            if(cartonFlaps[i]==null) continue;
            cartonFlaps[i].localPosition=closedFlapPositions[i];
            cartonFlaps[i].localRotation=closedFlapRotations[i];
        }
        if(tapeStrip!=null) tapeStrip.SetActive(true);
        flapsClosed=true;
        flapAnimation=null;
    }
}

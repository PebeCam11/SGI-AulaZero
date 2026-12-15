using UnityEngine;
using UnityEngine.XR;
using Bone = OVRSkeleton.BoneId;

namespace AulaZero
{
    public enum HandPose { None, Relaxed, Open, Fist, Pistol, Pinch }

    /// <summary>Lo que se sabe de una mano en un fotograma, venga de las gafas o del simulador.</summary>
    public struct HandState
    {
        public bool tracked;
        public bool simulated;                          // mano de teclado: apunta con el ratón
        public Vector3 wrist, palm, palmNormal;         // palmNormal sale de la palma
        public Vector3 indexTip, indexDirection;
        public float index, middle, ring, little;       // 0 dedo cerrado, 1 estirado
        public float systemPinch;                       // fuerza de la pinza según las gafas, o −1 si no hay dato
        public float pinchDistance, thumbDistance;      // del pulgar a la punta y al lateral del índice (m)
        public Vector3 pinchPoint;                      // entre las puntas del pulgar y el índice
        public bool hasPointer;
        public Ray pointer;                             // rayo de apuntado de las gafas
    }

    /// <summary>
    /// Una mano: lee su estado, reconoce la postura y los gestos. Los poderes y el menú consultan esta clase,
    /// nunca las articulaciones. Se actualiza antes que los demás scripts.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class Hand : MonoBehaviour
    {
        public OVRHand source;
        public OVRSkeleton skeleton;
        [Tooltip("trackingSpace del OVRCameraRig.")]
        public Transform trackingSpace;
        public bool isLeft;

        const float PoseConfirmSeconds = 0.06f;
        const float PalmDot = 0.6f;

        HandState m_State;
        HandPose m_Candidate;
        float m_CandidateTime;
        bool m_ThumbDown;

        public static Hand Left { get; private set; }
        public static Hand Right { get; private set; }

        public ref readonly HandState State => ref m_State;
        public HandPose Pose { get; private set; }
        public bool PalmToFace { get; private set; }
        public bool PalmUp { get; private set; }
        public bool Pinching { get; private set; }
        /// <summary>La pinza se ha cerrado en este fotograma.</summary>
        public bool PinchDown { get; private set; }
        /// <summary>De −1 a 1, cuánto mira la palma al cielo.</summary>
        public float Up { get; private set; }
        /// <summary>De −1 a 1, cuánto mira la palma a la cara.</summary>
        public float Face { get; private set; }
        /// <summary>Velocidad de la palma (m/s), suavizada.</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>El pulgar ha bajado en este fotograma con la mano en pistola.</summary>
        public bool TriggerDown { get; private set; }

        void OnEnable()
        {
            if (isLeft) Left = this; else Right = this;
        }

        void Update()
        {
            Process(XRSettings.isDeviceActive ? ReadHeadset() : HandSimulator.Read(isLeft), Time.unscaledDeltaTime);
        }

        // ---------------------------------------------------------------- lectura

        HandState ReadHeadset()
        {
            if (!source.IsTracked || !skeleton.IsInitialized || skeleton.Bones.Count <= (int)Bone.XRHand_LittleTip) return default;

            Vector3 At(Bone bone) => skeleton.Bones[(int)bone].Transform.position;
            float Extension(Bone root, Bone knuckle, Bone tip)
            {
                // Dirección del dedo respecto a la de su hueso dentro de la palma
                float dot = Vector3.Dot((At(knuckle) - At(root)).normalized, (At(tip) - At(knuckle)).normalized);
                return Mathf.InverseLerp(-0.2f, 0.9f, dot);
            }

            Vector3 wrist = At(Bone.XRHand_Wrist), knuckle = At(Bone.XRHand_IndexProximal);
            Vector3 thumb = At(Bone.XRHand_ThumbTip), tip = At(Bone.XRHand_IndexTip);
            var back = Vector3.Cross(knuckle - wrist, At(Bone.XRHand_LittleProximal) - wrist).normalized;
            var pose = source.PointerPose;
            return new HandState
            {
                tracked = true,
                wrist = wrist,
                palm = At(Bone.XRHand_Palm),
                palmNormal = isLeft ? back : -back,
                indexTip = tip,
                indexDirection = (tip - knuckle).normalized,
                index = Extension(Bone.XRHand_IndexMetacarpal, Bone.XRHand_IndexProximal, Bone.XRHand_IndexTip),
                middle = Extension(Bone.XRHand_MiddleMetacarpal, Bone.XRHand_MiddleProximal, Bone.XRHand_MiddleTip),
                ring = Extension(Bone.XRHand_RingMetacarpal, Bone.XRHand_RingProximal, Bone.XRHand_RingTip),
                little = Extension(Bone.XRHand_LittleMetacarpal, Bone.XRHand_LittleProximal, Bone.XRHand_LittleTip),
                systemPinch = source.IsDataValid ? source.GetFingerPinchStrength(OVRHand.HandFinger.Index) : -1f,
                pinchPoint = (thumb + tip) * 0.5f,
                pinchDistance = Vector3.Distance(thumb, tip),
                thumbDistance = Vector3.Distance(thumb, (knuckle + At(Bone.XRHand_IndexIntermediate)) * 0.5f),
                hasPointer = source.IsPointerPoseValid,
                pointer = new Ray(trackingSpace.TransformPoint(pose.localPosition),
                                  trackingSpace.TransformDirection(pose.localRotation * Vector3.forward)),
            };
        }

        // ---------------------------------------------------------------- gestos

        /// <summary>Reconoce los gestos de un estado. Público para poder probarlo sin gafas.</summary>
        public void Process(in HandState state, float deltaTime)
        {
            if (!state.tracked) Velocity = Vector3.zero;
            else if (m_State.tracked && deltaTime > 0f)
                Velocity = Vector3.Lerp(Velocity, (state.palm - m_State.palm) / deltaTime, 1f - Mathf.Exp(-25f * deltaTime));
            m_State = state;
            var settings = GameSettings.Instance;
            bool wasPinching = Pinching, wasDown = m_ThumbDown;
            Pinching = state.tracked && IsPinch(state, wasPinching, settings);

            var pose = Classify(state);
            if (pose != m_Candidate) (m_Candidate, m_CandidateTime) = (pose, 0f);
            else m_CandidateTime += deltaTime;
            // Una postura tiene que durar un poco para aceptarla; perder la mano es inmediato
            if (pose == HandPose.None || m_CandidateTime >= PoseConfirmSeconds) Pose = pose;

            bool flat = Pose is HandPose.Open or HandPose.Relaxed;
            // Al mirarse una mano baja la palma también queda algo hacia arriba: gana la dirección más parecida
            Up = state.tracked ? Vector3.Dot(state.palmNormal, Vector3.up) : 0f;
            Face = state.tracked ? Vector3.Dot(state.palmNormal, (Camera.main.transform.position - state.palm).normalized) : 0f;
            PalmUp = flat && Up > PalmDot && Up > Face;
            PalmToFace = flat && Face > PalmDot && !PalmUp;
            PinchDown = Pinching && !wasPinching;

            m_ThumbDown = state.tracked && state.thumbDistance < (wasDown ? settings.thumbUpDistance : settings.thumbDownDistance);
            TriggerDown = m_ThumbDown && !wasDown && Pose == HandPose.Pistol;
        }

        static bool IsPinch(in HandState state, bool was, GameSettings settings) => state.systemPinch >= 0f
            ? state.systemPinch >= (was ? settings.pinchRelease : settings.pinchActivate)
            : state.pinchDistance < (was ? settings.pinchReleaseDistance : settings.pinchActivateDistance);

        HandPose Classify(in HandState state)
        {
            if (!state.tracked) return HandPose.None;
            var settings = GameSettings.Instance;
            float open = settings.fingerOpen, closed = settings.fingerClosed;
            bool restClosed = state.middle < closed && state.ring < closed && state.little < closed;
            if (restClosed && state.index > open) return HandPose.Pistol;
            if (Pinching && !restClosed) return HandPose.Pinch;
            if (restClosed && state.index < closed) return HandPose.Fist;
            return state.index > open && state.middle > open && state.ring > open && state.little > open
                ? HandPose.Open : HandPose.Relaxed;
        }
    }
}

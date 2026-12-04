using System;
using System.Collections.Generic;
using UnityEngine;

// How one species approaches the player with an offer.
[Serializable]
public class CourierProfile
{
    public AnimalType animal;
    [Tooltip("Stops this far from the player (flat metres) …")]
    public float holdDistance = 2f;
    [Tooltip("… plus this × its bounds radius, so big animals keep more room.")]
    public float holdPerSize = 1f;
    [Tooltip("× the animal's own move speed while approaching; < 1 = careful.")]
    public float approachSpeed = 1f;
    [Tooltip("Keeps circling slowly at the hold distance instead of stopping (manta ray).")]
    public bool circleWhenArrived;
}

// Tuning for courier animals that deliver procedural quest offers (QuestCourierDispatcher, AnimalQuestGiver).
// Created by Riff → Setup Animal Quest Givers; without an asset the defaults below apply.
[CreateAssetMenu(fileName = "QuestCourierConfig", menuName = "Riff/Quest Courier Config")]
public class QuestCourierConfig : ScriptableObject
{
    // A courier's bounds radius is clamped to this, so a missing or huge renderer cannot push it far away.
    public const float MaxCourierSize = 6f;

    [Header("Approach")]
    [Tooltip("A courier only starts swimming to the player within this distance — no chase across the reef.")]
    public float approachStartRange = 45f;
    [Tooltip("Not spoken to within this many seconds of approaching (dialog / inventory / trade time excluded): gives up.")]
    public float giveUpSeconds = 45f;
    [Tooltip("Player swam farther away than this while it approached: gives up.")]
    public float giveUpDistance = 60f;
    [Tooltip("E reaches a courier within its hold distance plus this margin.")]
    public float talkReachMargin = 3f;

    [Header("Thanks")]
    [Tooltip("A finished offer is thanked above the animal within this distance, otherwise by notification.")]
    public float thanksNearDistance = 20f;
    [Tooltip("Seconds a spoken line stays above the animal.")]
    public float speechSeconds = 6f;

    [Header("Species")]
    public List<CourierProfile> profiles = new List<CourierProfile>
    {
        new CourierProfile { animal = AnimalType.Crab,     holdDistance = 1.2f, holdPerSize = 1f,   approachSpeed = 1.5f },
        new CourierProfile { animal = AnimalType.Turtle,   holdDistance = 2f,   holdPerSize = 1.2f, approachSpeed = 1.2f },
        new CourierProfile { animal = AnimalType.MantaRay, holdDistance = 3f,   holdPerSize = 1.2f, approachSpeed = 0.8f,
                             circleWhenArrived = true },
        new CourierProfile { animal = AnimalType.Shark,    holdDistance = 5f,   holdPerSize = 1.3f, approachSpeed = 0.6f },
    };

    public CourierProfile Profile(AnimalType animal)
    {
        if (profiles != null)
            foreach (CourierProfile profile in profiles)
                if (profile != null && profile.animal == animal) return profile;
        return new CourierProfile { animal = animal };
    }

    public float HoldDistance(AnimalType animal, float size)
    {
        CourierProfile profile = Profile(animal);
        return Mathf.Max(0.5f, profile.holdDistance + profile.holdPerSize * Mathf.Clamp(size, 0f, MaxCourierSize));
    }

    public static QuestCourierConfig OrDefault(QuestCourierConfig config) =>
        config != null ? config : CreateInstance<QuestCourierConfig>();
}

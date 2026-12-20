using UnityEngine;

// Field recordings layered with synthesized effects. The world, not the score,
// supplies direction and distance. Random pitch breaks up repeated strides.
public static class MonsterVoice
{
    public static readonly AudioClip Drag = Load("Drag"), Answer = Load("Answer"),
        Cut = Load("Cut"), Break = Load("Seize"), Borrowed = Load("Borrowed"), Skitter = Load("Skitter");
    public static readonly AudioClip[] Intakes = { Load("Rasp0"), Load("Rasp1"), Load("Rasp2") };
    static AudioClip Load(string name) => Resources.Load<AudioClip>("Acoustic/" + name);
}

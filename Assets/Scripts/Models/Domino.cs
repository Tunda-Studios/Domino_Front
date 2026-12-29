using System;

[Serializable]
public class Domino 
{
    public int left;
    public int right;

    public string ownerId;
    public int skin = -1;

    public Domino(int l, int r, string owner = null, int skin = -1)
    {
        left = l;
        right = r;
        ownerId = owner;
        this.skin = skin;
    }

    public Domino Flipped()
    {
        return new Domino(right, left, ownerId, skin);
    }

    public override string ToString()
    {
        return $"{left}|{right}";
    }

    public bool IsDouble()
    {
        return left == right;
    }

    public bool Contains(int value)
    {
        return left == value || right == value;
    }

}

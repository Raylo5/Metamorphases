using UnityEngine;

public class BitCrusher : MonoBehaviour
{
    [Range(1, 16)]
    // Lower = grittier. 16 is basically clean
    public int bitDepth = 8;

    [Range(1, 64)]
    // Holds each sample for this many frames
    // 1 = off
    // Higher = more lo-fi
    public int downsample = 4;

    [Range(0f, 1f)]
    // 0 = clean, 1 = fully crushed
    public float mix = 1f;

    private float[] held = new float[8];
    private int counter = 0;

    // Runs on the audio thread
    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (held.Length < channels) held = new float[channels];

        float levels = Mathf.Pow(2f, bitDepth - 1);
        int hold = Mathf.Max(1, downsample);

        for (int i = 0; i < data.Length; i += channels)
        {
            // Capture and quantize a new sample every "hold" frames
            if (counter == 0)
            {
                for (int c = 0; c < channels; c++)
                    held[c] = Mathf.Round(data[i + c] * levels) / levels;
            }

            counter++;
            if (counter >= hold) counter = 0;

            for (int c = 0; c < channels; c++)
                data[i + c] = Mathf.Lerp(data[i + c], held[c], mix);
        }
    }
}
// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

// A DiffSinger voice does not say whether it is male or female, so it is written down here: which of
// a score's `singer female` and `singer male` each voice answers to.
//
// To add or correct a voice, change one line and send a pull request. The key is the voice's folder
// name, the first part of `diffsinger/NAME`; a voice's speakers share its line. A voice not listed is
// simply a voice that does not say: it can still be chosen by name, and is offered for either gender.

/** The gender of each DiffSinger voice. */
export const DIFFSINGER_GENDERS: Readonly<Record<string, 'female' | 'male'>> = {
    // Its author's or the wiki's page says so.
    'TIGER': 'male',

    // Its author does not say; the character is drawn and presented as a girl (owner's decision 2026-11-26).
    // The voice Download a Voice offers: listed, a fresh computer's `singer female` comes to it without a note.
    'Qixuan': 'female',

    // Its author does not say; the voice's page calls her "she" (owner's decision 2026-11-30; Sonada sings with it).
    'Chiaki': 'female',

    // Not listed on purpose: Nishiren, a non-binary voice.
};

/** The gender of a DiffSinger voice by its folder name, or undefined when the table does not say. */
export function diffSingerGender(voice: string): 'female' | 'male' | undefined {
    return Object.hasOwn(DIFFSINGER_GENDERS, voice) ? DIFFSINGER_GENDERS[voice] : undefined;
}

# Lexnip

Lexnip helps language learners understand unfamiliar words encountered on screen.

## Language

**Lookup**:
A request to explain a word in the context where it appears.
_Avoid_: Search, AI Translation (when referring to the whole lookup)

**Lookup target**:
The word the learner wants to understand.
_Avoid_: Query, keyword

**Context**:
The surrounding text that helps establish the lookup target's meaning.

**Word definition**:
An English explanation of the lookup target's meaning in its context.
_Avoid_: Translation

**Translation language**:
The language the learner chooses for word and context translations. The default is Vietnamese.

**Word translation**:
A short equivalent or explanation in the selected translation language for the same contextual sense as the word definition.
_Avoid_: Word definition, context translation

**Context translation**:
A translation of the full captured text associated with a lookup target into the selected translation language.
_Avoid_: Sentence translation, word translation, screen translation

**Selection mode**:
An interaction in which the learner chooses a lookup target from recognized on-screen text.
_Avoid_: Screen translation (which implies translating the screen's contents)

**Direct lookup**:
A lookup initiated with the cursor already over the lookup target.

**Gamepad pointer**:
The pointer controlled by the gamepad for choosing a lookup target and interacting with the definition overlay. It is separate from the mouse cursor.

**Definition overlay**:
The on-screen presentation of a lookup target's word definition, word translation, and any requested context translation.

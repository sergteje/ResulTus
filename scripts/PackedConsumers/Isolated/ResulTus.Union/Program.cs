// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Union;

if (Option<int>.Some(42).Match(value => value, () => 0) != 42)
    throw new InvalidOperationException("Option matching failed.");

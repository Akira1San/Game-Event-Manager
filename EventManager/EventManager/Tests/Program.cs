using Game;

RunLexerTests();
RunParserTests();
RunSelfTestTests();
RunEffectsTests();
RunRuntimeTests();
RunInventoryTests();
RunContactTests();
RunRtsEconomyTests();
RunDataBindingTests();
RunConstructionTests();
RunRtsCombatTests();
RunRtsMinimapTests();
RunAbilityFeedbackTests();
RunRtsStatusTests();
RunMovementTests();
RunRpgDataTests();
RunAudioTests();
RunRtsOrderTests();
RunAirTests();
RunSelectionTests();
RunWordAuditTests();
RunSaveGameTests();
RunMarqueeTests();
RunCursorTests();
RunDialogueTests();
RunDialogueFileTests();
RunDialogueRunnerTests();
RunDialogueShippedTests();
RunUiListTests();
RunQuestTests();
RunGameFileTests();
RunAugTests();
RunKeyboardFileTests();

Console.WriteLine($"{passed} passed, {failed} failed");
if (failed > 0)
    Environment.Exit(1);

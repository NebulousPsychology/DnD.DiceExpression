# DnD.DiceExpression

Parse and evaluate expressions in d20-style [dice notation](https://wikipedia.org/wiki/Dice_notation)

## Supported Notations

(Only checked items are supported)

- [x] Standard AE75 `AdX`
- [ ] [Exploding](https://wikipedia.org/wiki/Dice_notation#Open-ended_variations) `AdX!` - add bonus dice for any which display the maximum result
- [ ] [Selective](https://wikipedia.org/wiki/Dice_notation#Selective_results)
  - Drop Highest `AdXdhY` (potential for confusion, additional `d` character)
  - Drop Lowest `AdXdlY` (potential for confusion, additional `d` character)
  - Keep Highest `AdXkhY`
  - Keep Lowest `AdXklY`
  - Compound-keep `AdX khH klL` (keep `H` highest, and `L` lowest)
  - ("player's choice" `kcY` is likely unsupportable, as it requires interactivity)
- [ ] [Fudge](https://wikipedia.org/wiki/Dice_notation#Dice_pools) `dF.#`

## Future work

- [ ] Implement additional notation features
- [ ] Remove legacy dependency on YamlDotNet
- [ ] [iterating-multiply operator](https://en.wikipedia.org/wiki/Dice_notation#Multipliers) `x`? it is unclear which operand is allowed to contain a d-operator
